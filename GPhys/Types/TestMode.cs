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
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using GPhys.Abstracts;
using GPhys.Types.Maps;
using GPhys.Types.Patches;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GPhys.Types
{
    //
    //
    //
    public class TestMode : MonoBehaviour
    {
        public const int DefaultPort = 27850;

        public static bool Enabled { get; private set; }
        // "why isnt this a Singleton" shhhhh
        public static TestMode Instance { get; private set; }

        public static readonly string[] Features =
        {
            "window",
            "audio",
            "loading",
            "intro",
            "achievements",
            "network",
            "maps",
            "lambdacaches",
            "psvr2",
            "lobby",
        };
        private static readonly HashSet<string> enabledFeatures = new(StringComparer.OrdinalIgnoreCase);

        public static bool Skips(string feature) => Enabled && !enabledFeatures.Contains(feature);

        public static bool Ready =>
            Plugin.Instance != null && Plugin.Instance.finishLoad &&
            (!Skips("lobby") || arenaState == ArenaState.Failed ||
             arenaState == ArenaState.Entered && MapManager.Instance != null && MapManager.Instance.isInAMap && MapManager.Instance.CanChangeMap);

        private enum ArenaState { NotStarted, Entering, Entered, Failed }
        private static ArenaState arenaState;

        private const float HitchSeconds = 0.02f;
        private struct Hitch { public float time, ms; public int frame; }
        private readonly List<Hitch> hitches = new();

        private static readonly string[] Args = Environment.GetCommandLineArgs();

        private readonly ConcurrentQueue<(string line, Action<string> reply)> pending = new();
        private TcpListener listener;
        private Thread acceptThread;
        private volatile bool running;

        private struct LogLine { public int id; public string type; public string text; public float time; }
        private readonly List<LogLine> logs = new();
        private readonly object logLock = new();
        private int nextLogId, errorCount, warningCount;
        private const int MaxLogs = 5000;

        private static string baseDir;

        private float fps;
        private int failures;

        public static void TryStart()
        {
            if (Instance != null || !HasFlag("-gphys-test") && GetArg("-gphys-test-script") == null) return;
            Enabled = true;
            ReadEnabledFeatures();
            var go = new GameObject("GPhys TestMode");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<TestMode>();
        }

        private static void ReadEnabledFeatures()
        {
            foreach (var f in (GetArg("-gphys-test-enable") ?? "").Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries))
                enabledFeatures.Add(f.Trim());
            string script = GetArg("-gphys-test-script");
            try
            {
                if (script != null && File.Exists(script))
                    foreach (string raw in File.ReadAllLines(script))
                    {
                        var parts = Tokenize(raw);
                        if (parts.Length > 1 && string.Equals(parts[0], "enable", StringComparison.OrdinalIgnoreCase))
                            for (int i = 1; i < parts.Length; i++) enabledFeatures.Add(parts[i]);
                    }
            }
            catch (Exception e) { Log.Warn($"[TestMode] Could not read the script's enable lines: {e.Message}"); }
        }

        private static bool HasFlag(string name) =>
            Args.Any(a => string.Equals(a, name, StringComparison.OrdinalIgnoreCase) || string.Equals(a, "-" + name, StringComparison.OrdinalIgnoreCase));

        private static string GetArg(string name)
        {
            for (int i = 0; i < Args.Length - 1; i++)
                if (string.Equals(Args[i], name, StringComparison.OrdinalIgnoreCase) || string.Equals(Args[i], "-" + name, StringComparison.OrdinalIgnoreCase))
                    return Args[i + 1];
            return null;
        }

        private void Awake()
        {
            Application.logMessageReceivedThreaded += OnLog;
            Application.runInBackground = true;
            if (Skips("audio")) AudioListener.volume = 0f;
            if (Skips("window")) StartCoroutine(KeepWindowHidden());
            StartCoroutine(EnterArenaWhenLoaded());

            int port = int.TryParse(GetArg("-gphys-test-port"), out int p) ? p : DefaultPort;
            try
            {
                listener = new TcpListener(IPAddress.Loopback, port);
                listener.Start();
                running = true;
                acceptThread = new Thread(AcceptLoop) { IsBackground = true, Name = "GPhys TestMode" };
                acceptThread.Start();
                Log.Warn($"[TestMode] Listening for test commands on 127.0.0.1:{port}");
            }
            catch (Exception e)
            {
                Log.Exception(e, $"[TestMode] Could not listen on port {port}");
            }

            string script = GetArg("-gphys-test-script");
            baseDir = GetArg("-gphys-test-dir") ?? (script != null ? Path.GetDirectoryName(Path.GetFullPath(script)) : Directory.GetCurrentDirectory());
            if (script != null) StartCoroutine(RunScript(script));
        }

        private void OnDestroy()
        {
            running = false;
            Application.logMessageReceivedThreaded -= OnLog;
            HideLocalPlayerRig(false);
            if (testCamera != null) Destroy(testCamera.gameObject);
            try { listener?.Stop(); }
            catch (Exception e) { Log.Chatty($"TestMode.OnDestroy shrugged off {e.GetType().Name}: {e.Message}"); }
            if (Instance == this) Instance = null;
        }

        private void OnLog(string condition, string stackTrace, LogType type)
        {
            lock (logLock)
            {
                if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errorCount++;
                else if (type == LogType.Warning) warningCount++;
                string text = type == LogType.Exception && !string.IsNullOrEmpty(stackTrace) ? condition + "\n" + stackTrace : condition;
                logs.Add(new LogLine { id = nextLogId++, type = type.ToString(), text = text, time = Time.realtimeSinceStartup });
                if (logs.Count > MaxLogs) logs.RemoveRange(0, logs.Count - MaxLogs);
            }
        }

        private void AcceptLoop()
        {
            while (running)
            {
                TcpClient client;
                try { client = listener.AcceptTcpClient(); }
                catch { if (!running) return; continue; }
                new Thread(() => ClientLoop(client)) { IsBackground = true, Name = "GPhys TestMode client" }.Start();
            }
        }

        private void ClientLoop(TcpClient client)
        {
            using (client)
            using (var stream = client.GetStream())
            using (var reader = new StreamReader(stream, new UTF8Encoding(false)))
            using (var writer = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" })
            {
                try
                {
                    string line;
                    while (running && (line = reader.ReadLine()) != null)
                    {
                        if (string.IsNullOrWhiteSpace(line)) continue;
                        using var done = new ManualResetEventSlim();
                        string response = null;
                        pending.Enqueue((line, r => { response = r; done.Set(); }));
                        done.Wait();
                        writer.WriteLine(response);
                    }
                }
                catch (IOException e) { Log.Chatty($"TestMode client hung up ({e.GetType().Name}): {e.Message}"); }
                catch (ObjectDisposedException e) { Log.Chatty($"TestMode client hung up ({e.GetType().Name}): {e.Message}"); }
            }
        }

        #region Background running

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool EnumThreadWindows(uint threadId, EnumWindowsProc callback, IntPtr param);
        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        private static extern uint GetCurrentThreadId();
        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr param);
        private const int SW_HIDE = 0, SW_SHOW = 5;

        private static void SetWindowsShown(bool shown)
        {
            if (Application.platform != RuntimePlatform.WindowsPlayer) return;
            try
            {
                EnumThreadWindows(GetCurrentThreadId(), (hwnd, _) =>
                {
                    if (shown != IsWindowVisible(hwnd)) ShowWindow(hwnd, shown ? SW_SHOW : SW_HIDE);
                    return true;
                }, IntPtr.Zero);
            }
            catch (Exception e) { Log.Warn($"[TestMode] Could not {(shown ? "show" : "hide")} the window: {e.Message}"); }
        }

        private static IEnumerator KeepWindowHidden()
        {
            while (Skips("window"))
            {
                SetWindowsShown(false);
                yield return new WaitForSecondsRealtime(Plugin.Instance != null && Plugin.Instance.finishLoad ? 2f : 0.25f);
            }
        }

        private static IEnumerator EnterArenaWhenLoaded()
        {
            while (Plugin.Instance == null || !Plugin.Instance.finishLoad) yield return null;
            if (!Skips("lobby")) yield break;
            while (MapManager.Instance == null || !MapManager.Instance.CanChangeMap) yield return null;
            yield return null;
            arenaState = ArenaState.Entering;
            MapManager.EnterMap(typeof(TestArena));
            float start = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - start < 120f)
            {
                var maps = MapManager.Instance;
                if (maps != null && maps.isInAMap && maps.CurrentMap is TestArena && maps.CanChangeMap)
                {
                    arenaState = ArenaState.Entered;
                    Log.Info("[TestMode] In TestArena.");
                    yield break;
                }
                yield return null;
            }
            arenaState = ArenaState.Failed;
            Log.Error("[TestMode] TestArena didn't load within 120 s; staying in the Gorilla Tag map.");
        }

        private JObject Enable(string[] parts)
        {
            if (parts.Length < 2) return Fail("usage: enable <feature> (" + string.Join(", ", Features) + ")");
            var now = new JArray();
            for (int i = 1; i < parts.Length; i++)
            {
                string f = parts[i];
                if (!Features.Contains(f, StringComparer.OrdinalIgnoreCase)) return Fail($"unknown feature '{f}' ({string.Join(", ", Features)})");
                enabledFeatures.Add(f);
                if (f.Equals("window", StringComparison.OrdinalIgnoreCase)) { SetWindowsShown(true); now.Add(f); }
                else if (f.Equals("audio", StringComparison.OrdinalIgnoreCase)) { AudioListener.volume = 1f; now.Add(f); }
            }
            return Ok(new JObject { ["applied_now"] = now, ["enabled"] = new JArray(enabledFeatures.OrderBy(f => f)) });
        }

        private static JObject Perf(string[] parts)
        {
            if (parts.Length > 1 && parts[1].Equals("reset", StringComparison.OrdinalIgnoreCase)) { PerfProbe.Reset(); return Ok(); }
            var list = new JArray();
            foreach (var (name, stat) in PerfProbe.All())
                list.Add(new JObject { ["name"] = name, ["count"] = stat.Count, ["total_ms"] = Math.Round(stat.Total, 1),
                    ["avg_ms"] = Math.Round(stat.Total / Math.Max(1, stat.Count), 2), ["max_ms"] = Math.Round(stat.Max, 1) });
            return Ok(new JObject { ["probes"] = list });
        }

        private JObject Hitches(string[] parts)
        {
            float since = parts.Length > 1 && TryFloat(parts[1], out float s) && s > 0f ? Time.realtimeSinceStartup - s : 0f;
            float minMs = parts.Length > 2 && TryFloat(parts[2], out float m) ? m : 50f;
            var list = new JArray();
            foreach (var h in hitches.Where(h => h.time >= since && h.ms >= minMs))
                list.Add(new JObject { ["time"] = Math.Round(h.time, 2), ["ms"] = Math.Round(h.ms, 1), ["frame"] = h.frame });
            return Ok(new JObject { ["hitches"] = list, ["count"] = list.Count,
                ["worst_ms"] = list.Count > 0 ? list.Max(h => h["ms"].Value<double>()) : 0.0 });
        }

        #endregion

        private void Update()
        {
            fps = Mathf.Lerp(fps, 1f / Mathf.Max(Time.unscaledDeltaTime, 1e-4f), 0.1f);
            if (Time.unscaledDeltaTime > HitchSeconds && Time.frameCount > 10)
            {
                hitches.Add(new Hitch { time = Time.realtimeSinceStartup, ms = Time.unscaledDeltaTime * 1000f, frame = Time.frameCount });
                if (hitches.Count > 2000) hitches.RemoveRange(0, hitches.Count - 2000);
            }
            while (pending.TryDequeue(out var request))
                StartCoroutine(Execute(request.line, result => request.reply(result.ToString(Newtonsoft.Json.Formatting.None))));
        }

        #region Commands

        private static JObject Ok(JObject data = null) { var o = data ?? new JObject(); o["ok"] = true; return o; }
        private static JObject Fail(string error) => new JObject { ["ok"] = false, ["error"] = error };

        private static readonly string[] Help =
        {
            "help                          this list",
            "ping                          replies at once",
            "status                        load state, map, zone, fps, player, node and NPC counts, error counts",
            "console <command line>        run a GPhys console command; replies with the log lines it printed",
            "logs [sinceId] [max]          log lines after sinceId (default: the last 100)",
            "errors [max]                  the most recent errors and exceptions",
            "npcs                          every spawned NPC: type, position, velocity, health",
            "ent_fire <name> <input> [parameter]  poke a source map entity by targetname or classname",
            "walk <npc> <x y z> [run]      stop them thinking and send them somewhere",
            "route <npc>                   what they're walking on: straight, nodes or mesh, and the points left",
            "gaze [npc]                    where talking actors look, what they play and which face muscles are on",
            "prefabs [filter]              spawnable prefab and custom-spawnable names (for spawn)",
            "spawn <name> [x y z]          spawn by spawn-menu name (\"Human Grunt\" or Human_Grunt) or prefab name (HGrunt_P),",
            "                              3 m ahead of the player when no position is given",
            "clear_npcs                    destroy every spawned NPC",
            "enable <feature...>           turn a left-out feature back on (window, audio now; others only via launch/script)",
            "hitches [seconds] [ms]        frames slower than ms (default 50, recorded from 20) in the last N seconds (0 = all)",
            "perf [reset]                  timed work (PerfProbe): count, total, max ms per probe; reset clears",
            "hurt <npc> <amount> [type]    damage an NPC (type, name or index from npcs; type: Bullet, Blast, Crush...)",
            "teleport <x y z> [yaw]        move the player",
            "player                        player position and facing",
            "tree <name> [depth]           an object's (or NPC's) child hierarchy: local pose and components",
            "find <objectName>             position of a GameObject by name (and its rigidbody: velocity, mass, gravity)",
            "map <name>                    enter a map; unload  leaves it",
            "wait <seconds>                reply after that many real seconds",
            "wait_ready [timeout]          reply once GPhys has finished loading and the player is in TestArena",
            "wait_map [timeout]            reply once no map change or loading room is in progress",
            "timescale <scale>             set Time.timeScale",
            "camera pos <x y z> [yaw pitch]  turn on the test camera (drawn over every other camera) at a spot",
            "camera lookat <x y z>         aim the test camera at a point",
            "camera follow <npc> [dist] [height]  keep the test camera on an NPC (type, name or index from npcs)",
            "camera fov <degrees>          test camera field of view",
            "camera off                    back to the game's own view",
            "screenshot <path> [scale]     save a screenshot (png)",
            "check <field> <op> <value>    fail unless a status field compares true (op: == != < <= > >=)",
            "quit [exitCode]               quit the game",
        };

        private IEnumerator Execute(string line, Action<JObject> reply)
        {
            string[] parts = Tokenize(line);
            string cmd = parts.Length > 0 ? parts[0].ToLowerInvariant() : "";
            JObject result = null;
            IEnumerator wait = null;

            try
            {
                switch (cmd)
                {
                    case "help": result = Ok(new JObject { ["commands"] = new JArray(Help) }); break;
                    case "ping": result = Ok(new JObject { ["time"] = Time.realtimeSinceStartup }); break;
                    case "status": result = Ok(Status()); break;
                    case "console": result = RunConsole(line.Substring(line.IndexOf(' ') < 0 ? line.Length : line.IndexOf(' ') + 1)); break;
                    case "logs": result = Logs(parts); break;
                    case "errors": result = Errors(parts); break;
                    case "npcs": result = Ok(new JObject { ["npcs"] = Npcs() }); break;
                    case "ent_fire":
                        if (parts.Length < 3) { result = Fail("usage: ent_fire <name> <input> [parameter]"); break; }
                        var io = FindObjectOfType<Maps.Source.SourceEntityIO>();
                        result = !io ? Fail("no source map loaded") :
                            Ok(new JObject { ["hits"] = io.FireNamed(parts[1], parts[2], parts.Length > 3 ? string.Join(" ", parts.Skip(3)) : "") });
                        break;
                    case "walk":
                        var walker = parts.Length > 4 ? FindNpc(parts[1]) : null;
                        if (!walker || !TryVec(parts, 2, out var spot)) { result = Fail("usage: walk <npc> <x y z> [run]"); break; }
                        if (walker is not Maps.Source.ISourceScriptBody legs) { result = Fail("that one doesn't walk like an actor"); break; }
                        walker.disableThinking = true;
                        bool off = legs.ScriptMoveTo(spot, parts.Length > 5);
                        result = Ok(new JObject { ["moving"] = off, ["route"] = Route(walker) });
                        break;
                    case "route":
                        var going = parts.Length > 1 ? FindNpc(parts[1]) : null;
                        result = going ? Ok(new JObject { ["at"] = Vec(going.transform.position), ["route"] = Route(going) }) : Fail("usage: route <npc>");
                        break;
                    case "gaze": result = Gaze(parts); break;
                    case "spawn": result = Spawn(parts); break;
                    case "prefabs": result = Prefabs(parts); break;
                    case "clear_npcs": result = ClearNpcs(); break;
                    case "hurt": result = Hurt(parts); break;
                    case "enable": result = Enable(parts); break;
                    case "hitches": result = Hitches(parts); break;
                    case "perf": result = Perf(parts); break;
                    case "teleport": result = Teleport(parts); break;
                    case "player": result = Ok(PlayerInfo()); break;
                    case "find": result = Find(parts); break;
                    case "tree": result = Tree(parts); break;
                    case "map":
                        if (parts.Length < 2) { result = Fail("usage: map <name>"); break; }
                        MapManager.EnterMap(parts[1]);
                        result = Ok();
                        break;
                    case "unload": MapManager.ExitMap(); result = Ok(); break;
                    case "camera": result = CameraCommand(parts); break;
                    case "timescale":
                        if (parts.Length < 2 || !TryFloat(parts[1], out float ts)) { result = Fail("usage: timescale <scale>"); break; }
                        Time.timeScale = ts;
                        result = Ok();
                        break;
                    case "check": result = Check(parts); break;
                    case "quit":
                        int code = parts.Length > 1 && int.TryParse(parts[1], out int c) ? c : 0;
                        reply(Ok());
                        Application.Quit(code);
                        yield break;
                    case "wait": wait = Wait(parts, r => result = r); break;
                    case "wait_ready": wait = WaitUntil(parts, () => Ready, "GPhys to finish loading", r => result = r); break;
                    case "wait_map":
                        wait = WaitUntil(parts, () => MapManager.Instance != null && MapManager.Instance.CanChangeMap && MapManager.Instance.LoadingMap == null,
                            "the map change", r => result = r);
                        break;
                    case "screenshot": wait = Screenshot(parts, r => result = r); break;
                    default: result = Fail($"unknown command '{cmd}' (send help)"); break;
                }
            }
            catch (Exception e)
            {
                result = Fail(e.GetType().Name + ": " + e.Message);
            }

            if (wait != null) yield return wait;
            reply(result ?? Fail("no result"));
        }

        private JObject Status()
        {
            var plugin = Plugin.Instance;
            var maps = MapManager.Instance;
            int ground = 0, air = 0;
            foreach (var node in PathFinder.Nodes)
            {
                if (node.Type == PathFinder.PathNode.NodeType.Ground) ground++;
                else if (node.Type == PathFinder.PathNode.NodeType.Air) air++;
            }
            int errors, warnings, lastLog;
            lock (logLock) { errors = errorCount; warnings = warningCount; lastLog = nextLogId - 1; }

            var o = new JObject
            {
                ["ready"] = Ready,
                ["test_features_on"] = new JArray(enabledFeatures.OrderBy(f => f)),
                ["scene"] = SceneManager.GetActiveScene().name,
                ["zone"] = PathFinder.ActiveZoneKey(),
                ["in_map"] = maps != null && maps.isInAMap,
                ["map"] = maps?.CurrentMap != null ? maps.CurrentMap.GetType().Name : null,
                ["loading_map"] = maps?.LoadingMap != null ? maps.LoadingMap.GetType().Name : null,
                ["changing_map"] = maps != null && !maps.CanChangeMap,
                ["fps"] = Math.Round(fps, 1),
                ["timescale"] = Time.timeScale,
                ["time"] = Math.Round(Time.realtimeSinceStartup, 2),
                ["ground_nodes"] = ground,
                ["air_nodes"] = air,
                ["nodes_loading"] = PathFinder.IsLoading,
                ["npcs"] = Plugin.SpawnedGNPCs_GNPCType.Count(n => n != null),
                ["errors"] = errors,
                ["warnings"] = warnings,
                ["last_log"] = lastLog,
                ["script_failures"] = failures,
            };
            o.Merge(PlayerInfo());
            o["camera"] = testCamera != null && testCamera.enabled
                ? new JObject { ["position"] = Vec(testCamera.transform.position), ["forward"] = Vec(testCamera.transform.forward),
                    ["following"] = followTarget != null ? followTarget.name : null }
                : null;
            return o;
        }

        private JObject RunConsole(string commandLine)
        {
            if (string.IsNullOrWhiteSpace(commandLine)) return Fail("usage: console <command line>");
            var console = GConsole.Instance;
            if (console == null) return Fail("the console isn't up yet");
            int from;
            lock (logLock) from = nextLogId;
            console.OnCommandEntered(commandLine);
            return Ok(new JObject { ["output"] = LogsSince(from - 1, 200) });
        }

        private JArray LogsSince(int sinceId, int max)
        {
            var list = new JArray();
            lock (logLock)
            {
                foreach (var l in logs.Where(l => l.id > sinceId).Take(max))
                    list.Add(new JObject { ["id"] = l.id, ["type"] = l.type, ["time"] = Math.Round(l.time, 2), ["text"] = l.text });
            }
            return list;
        }

        private JObject Logs(string[] parts)
        {
            int max = parts.Length > 2 && int.TryParse(parts[2], out int m) ? m : 500;
            int since;
            if (parts.Length > 1 && int.TryParse(parts[1], out int s)) since = s;
            else lock (logLock) since = nextLogId - 101;
            return Ok(new JObject { ["logs"] = LogsSince(since, max) });
        }

        private JObject Errors(string[] parts)
        {
            int max = parts.Length > 1 && int.TryParse(parts[1], out int m) ? m : 50;
            var list = new JArray();
            lock (logLock)
            {
                foreach (var l in logs.Where(l => l.type is "Error" or "Exception" or "Assert").Reverse().Take(max).Reverse())
                    list.Add(new JObject { ["id"] = l.id, ["type"] = l.type, ["time"] = Math.Round(l.time, 2), ["text"] = l.text });
                return Ok(new JObject { ["total"] = errorCount, ["errors"] = list });
            }
        }

        private static JArray Npcs()
        {
            var list = new JArray();
            foreach (var npc in Plugin.SpawnedGNPCs_GNPCType)
            {
                if (npc == null) continue;
                var rb = npc.GetComponent<Rigidbody>();
                list.Add(new JObject
                {
                    ["type"] = npc.GetType().Name,
                    ["name"] = npc.gameObject.name,
                    ["active"] = npc.gameObject.activeInHierarchy,
                    ["position"] = Vec(npc.transform.position),
                    ["velocity"] = rb != null ? Vec(rb.linearVelocity) : null,
                    ["health"] = npc.CurrentHealth,
                    ["dead"] = npc.IsDead,
                    ["state"] = SafeState(npc),
                });
            }
            return list;
        }

        private static string SafeState(GNPC npc)
        {
            try { return npc.GetCurrentState(); } catch { return null; }
        }

        private static JObject Route(GNPC npc)
        {
            if (npc is not GPhys.Types.Objects.GActor { SourceLegs: { } legs }) return new JObject { ["way"] = "agent" };
            return new JObject
            {
                ["way"] = legs.Used.ToString(), ["speed"] = legs.Velocity.magnitude, ["left"] = legs.Remaining,
                ["points"] = new JArray(legs.Points.Skip(legs.Next).Select(Vec)),
            };
        }

        private static JObject Hurt(string[] parts)
        {
            if (parts.Length < 3 || !TryFloat(parts[2], out float amount)) return Fail("usage: hurt <npc> <amount> [type]");
            var npc = FindNpc(parts[1]);
            if (npc == null) return Fail($"no NPC matching '{parts[1]}' (see npcs)");
            var type = GTHealth.DamageType.Bullet;
            if (parts.Length > 3 && !Enum.TryParse(parts[3], true, out type)) return Fail($"unknown damage type '{parts[3]}'");
            var cam = Camera.main;
            Vector3 from = cam != null ? cam.transform.position : npc.transform.position + Vector3.up;
            Vector3 normal = (from - npc.transform.position).normalized;
            npc.TakeDamage(amount, type, npc.transform.position + normal * 0.1f, normal);
            return Ok(new JObject { ["health"] = npc == null ? 0f : npc.CurrentHealth, ["dead"] = npc == null || npc.IsDead });
        }

        private static JObject Spawn(string[] parts)
        {
            if (parts.Length < 2) return Fail("usage: spawn <name> [x y z]");
            if (Plugin.Instance == null || !Plugin.Instance.finishLoad) return Fail("GPhys hasn't finished loading");
            Vector3 pos;
            if (parts.Length >= 5)
            {
                if (!TryVec(parts, 2, out pos)) return Fail("bad position");
            }
            else
            {
                var head = PlayerHead();
                if (head == null) return Fail("no player to spawn in front of");
                Vector3 fwd = head.forward; fwd.y = 0f;
                pos = head.position + (fwd.sqrMagnitude > 1e-4f ? fwd.normalized : Vector3.forward) * 3f;
            }
            var entry = Plugin.Instance.allPrefabs.FirstOrDefault(o => o.SpawnFunc != null && o.Info != null &&
                string.Equals(o.Info.NickName, parts[1].Replace('_', ' '), StringComparison.OrdinalIgnoreCase));
            GameObject go;
            using (PerfProbe.Time("spawn " + parts[1]))
                go = entry != null ? entry.SpawnFunc(pos, Quaternion.identity) : Plugin.Instance.SpawnObjectWithName(parts[1], pos, Quaternion.identity);
            if (go == null) return Fail($"nothing spawned for '{parts[1]}'");
            return Ok(new JObject { ["name"] = go.name, ["position"] = Vec(go.transform.position) });
        }

        private static JObject Prefabs(string[] parts)
        {
            var plugin = Plugin.Instance;
            if (plugin == null) return Fail("GPhys hasn't started yet");
            string filter = parts.Length > 1 ? parts[1] : null;
            var names = plugin.allPrefabs.Where(o => o.Prefab != null).Select(o => o.Info?.NickName != null ? $"{o.Prefab.name} ({o.Info.NickName})" : o.Prefab.name)
                .Concat(plugin.customSpawnables.Keys)
                .Where(n => filter == null || n.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0)
                .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(n => n, StringComparer.OrdinalIgnoreCase);
            return Ok(new JObject { ["names"] = new JArray(names) });
        }

        private static JObject ClearNpcs()
        {
            int n = 0;
            foreach (var npc in Plugin.SpawnedGNPCs_GNPCType.ToArray())
            {
                if (npc == null) continue;
                Destroy(npc.gameObject);
                n++;
            }
            return Ok(new JObject { ["destroyed"] = n });
        }

        private static JObject Teleport(string[] parts)
        {
            if (!TryVec(parts, 1, out Vector3 pos)) return Fail("usage: teleport <x y z> [yaw]");
            if (parts.Length > 4 && TryFloat(parts[4], out float yaw)) GayPatch.TeleportPlayer(pos, yaw);
            else GayPatch.TeleportPlayer(pos);
            return Ok();
        }

        private static Transform PlayerHead()
        {
            var tagger = GorillaTagger.Instance;
            if (tagger != null && tagger.headCollider != null) return tagger.headCollider.transform;
            return Camera.main != null ? Camera.main.transform : null;
        }

        private static JObject PlayerInfo()
        {
            var head = PlayerHead();
            if (head == null) return new JObject { ["player"] = null };
            return new JObject
            {
                ["player"] = Vec(head.position),
                ["player_yaw"] = Math.Round(head.eulerAngles.y, 1),
            };
        }

        private static JObject Find(string[] parts)
        {
            if (parts.Length < 2) return Fail("usage: find <objectName>");
            var go = GameObject.Find(parts[1]);
            if (go == null) return Fail($"no active object named '{parts[1]}'");
            var result = new JObject { ["name"] = go.name, ["position"] = Vec(go.transform.position), ["active"] = go.activeInHierarchy };
            var body = go.GetComponentInParent<Rigidbody>();
            if (body)
                result["rigidbody"] = new JObject
                {
                    ["velocity"] = Vec(body.linearVelocity), ["mass"] = body.mass, ["gravity"] = body.useGravity,
                    ["kinematic"] = body.isKinematic, ["drag"] = body.linearDamping, ["colliders"] = go.GetComponentsInChildren<Collider>().Length,
                };
            return Ok(result);
        }

        private static JObject Tree(string[] parts)
        {
            if (parts.Length < 2) return Fail("usage: tree <objectName|npc> [depth]");
            var go = GameObject.Find(parts[1]);
            if (go == null)
            {
                var npc = FindNpc(parts[1]);
                if (npc != null) go = npc.gameObject;
            }
            if (go == null) return Fail($"no object or NPC '{parts[1]}'");
            int depth = parts.Length > 2 && int.TryParse(parts[2], out int d) ? d : 64;
            var lines = new JArray();
            void Walk(Transform t, int level)
            {
                var comps = t.GetComponents<Component>().Where(c => c != null && c is not Transform).Select(c =>
                {
                    string n = c.GetType().Name;
                    var data = c.GetType().GetField("m_Data", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.GetValue(c);
                    var target = data?.GetType().GetField("m_ConstrainedObject", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.GetValue(data) as Transform;
                    return target ? $"{n}->{target.name}" : n;
                });
                var e = t.localEulerAngles;
                lines.Add($"{new string(' ', level * 2)}{t.name}  pos({t.localPosition.x:0.###},{t.localPosition.y:0.###},{t.localPosition.z:0.###}) rot({e.x:0.#},{e.y:0.#},{e.z:0.#}) [{string.Join(", ", comps)}]");
                if (level >= depth) return;
                foreach (Transform child in t) Walk(child, level + 1);
            }
            Walk(go.transform, 0);
            return Ok(new JObject { ["tree"] = lines });
        }

        private JObject Check(string[] parts)
        {
            if (parts.Length < 4) return Fail("usage: check <field> <op> <value>");
            var status = Status();
            var token = status[parts[1]];
            if (token == null) return Fail($"no status field '{parts[1]}'");
            string op = parts[2], expected = parts[3];
            bool pass;
            if (token.Type is JTokenType.Integer or JTokenType.Float && TryFloat(expected, out float want))
            {
                double have = token.Value<double>();
                pass = op switch
                {
                    "==" => Math.Abs(have - want) < 1e-6, "!=" => Math.Abs(have - want) >= 1e-6,
                    "<" => have < want, "<=" => have <= want, ">" => have > want, ">=" => have >= want,
                    _ => throw new ArgumentException($"unknown operator '{op}'"),
                };
            }
            else
            {
                string have = token.Type == JTokenType.Null ? "null" : token.ToString();
                bool eq = string.Equals(have, expected, StringComparison.OrdinalIgnoreCase);
                pass = op switch { "==" => eq, "!=" => !eq, _ => throw new ArgumentException($"'{op}' needs a number") };
            }
            var o = new JObject { ["field"] = parts[1], ["value"] = token, ["expected"] = $"{op} {expected}" };
            if (pass) return Ok(o);
            o["ok"] = false;
            o["error"] = $"check failed: {parts[1]} = {token} (expected {op} {expected})";
            return o;
        }

        private static IEnumerator Wait(string[] parts, Action<JObject> done)
        {
            if (parts.Length < 2 || !TryFloat(parts[1], out float seconds)) { done(Fail("usage: wait <seconds>")); yield break; }
            yield return new WaitForSecondsRealtime(seconds);
            done(Ok());
        }

        private static IEnumerator WaitUntil(string[] parts, Func<bool> condition, string what, Action<JObject> done)
        {
            float timeout = parts.Length > 1 && TryFloat(parts[1], out float t) ? t : 120f;
            float start = Time.realtimeSinceStartup;
            while (!SafeCheck(condition))
            {
                if (Time.realtimeSinceStartup - start > timeout) { done(Fail($"timed out after {timeout:0.#} s waiting for {what}")); yield break; }
                yield return null;
            }
            done(Ok(new JObject { ["waited"] = Math.Round(Time.realtimeSinceStartup - start, 2) }));
        }

        private static bool SafeCheck(Func<bool> condition)
        {
            try { return condition(); } catch { return false; }
        }

        private static IEnumerator Screenshot(string[] parts, Action<JObject> done)
        {
            if (parts.Length < 2) { done(Fail("usage: screenshot <path> [scale]")); yield break; }
            string path = Path.GetFullPath(Path.Combine(baseDir ?? Directory.GetCurrentDirectory(), parts[1]));
            int scale = parts.Length > 2 && int.TryParse(parts[2], out int s) ? Mathf.Clamp(s, 1, 4) : 1;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            if (File.Exists(path)) File.Delete(path);
            bool useTest = testCamera != null && testCamera.enabled;
            var cam = useTest ? testCamera : Camera.main;
            if (cam == null) { done(Fail("no camera to render")); yield break; }
            yield return new WaitForEndOfFrame();
            try
            {
                int w = Mathf.Max(Screen.width, 1280), h = Mathf.Max(Screen.height, 720);
                if (w * 9 != h * 16) h = w * 9 / 16;
                File.WriteAllBytes(path, RenderCamera(cam, w * scale, h * scale));
                done(Ok(new JObject { ["path"] = path, ["camera"] = useTest ? "test" : "player" }));
            }
            catch (Exception e) { done(Fail("render failed: " + e.Message)); }
        }

        #endregion

        #region Test camera

        private static Camera testCamera;
        private static Transform followTarget;
        private static readonly List<Renderer> hiddenLocalRig = new List<Renderer>();
        private static float followDistance = 20f, followHeight = 8f;
        private const float TestCameraDepth = 1000f;

        private static Camera EnsureTestCamera()
        {
            if (testCamera != null) { testCamera.enabled = true; HideLocalPlayerRig(true); return testCamera; }
            var go = new GameObject("GPhys TestMode Camera");
            DontDestroyOnLoad(go);
            testCamera = go.AddComponent<Camera>();
            var source = Camera.main;
            if (source != null)
            {
                testCamera.CopyFrom(source);
                go.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
            }
            testCamera.targetTexture = null;
            testCamera.stereoTargetEye = StereoTargetEyeMask.None;
            testCamera.depth = TestCameraDepth;
            testCamera.farClipPlane = Mathf.Max(testCamera.farClipPlane, 3000f);
            testCamera.nearClipPlane = 0.05f;
            testCamera.fieldOfView = 70f;
            testCamera.enabled = true;
            HideLocalPlayerRig(true);
            return testCamera;
        }

        private static void HideLocalPlayerRig(bool hide)
        {
            if (hide)
            {
                foreach (var r in Resources.FindObjectsOfTypeAll<Renderer>())
                {
                    if (!r || !r.gameObject.scene.IsValid() || hiddenLocalRig.Contains(r)) continue;
                    bool local = false;
                    for (var t = r.transform; t; t = t.parent) if (t.name == "Local VRRig") { local = true; break; }
                    if (!local) continue;
                    r.forceRenderingOff = true;
                    hiddenLocalRig.Add(r);
                }
                return;
            }
            foreach (var r in hiddenLocalRig) if (r) r.forceRenderingOff = false;
            hiddenLocalRig.Clear();
        }

        private static JObject CameraCommand(string[] parts)
        {
            string sub = parts.Length > 1 ? parts[1].ToLowerInvariant() : "";
            switch (sub)
            {
                case "off":
                    followTarget = null;
                    if (testCamera != null) testCamera.enabled = false;
                    HideLocalPlayerRig(false);
                    return Ok();
                case "pos":
                {
                    if (!TryVec(parts, 2, out Vector3 pos)) return Fail("usage: camera pos <x y z> [yaw pitch]");
                    var cam = EnsureTestCamera();
                    followTarget = null;
                    cam.transform.position = pos;
                    if (parts.Length > 6 && TryFloat(parts[5], out float yaw) && TryFloat(parts[6], out float pitch))
                        cam.transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
                    else if (parts.Length > 5 && TryFloat(parts[5], out float yawOnly))
                        cam.transform.rotation = Quaternion.Euler(0f, yawOnly, 0f);
                    return Ok(new JObject { ["position"] = Vec(pos) });
                }
                case "lookat":
                {
                    if (!TryVec(parts, 2, out Vector3 at)) return Fail("usage: camera lookat <x y z>");
                    var cam = EnsureTestCamera();
                    followTarget = null;
                    cam.transform.LookAt(at);
                    return Ok();
                }
                case "follow":
                {
                    if (parts.Length < 3) return Fail("usage: camera follow <npc> [distance] [height]");
                    var npc = FindNpc(parts[2]);
                    if (npc == null) return Fail($"no NPC matching '{parts[2]}' (see npcs)");
                    followDistance = parts.Length > 3 && TryFloat(parts[3], out float d) ? d : 20f;
                    followHeight = parts.Length > 4 && TryFloat(parts[4], out float h) ? h : followDistance * 0.4f;
                    EnsureTestCamera();
                    followTarget = npc.transform;
                    UpdateFollow(true);
                    return Ok(new JObject { ["following"] = npc.gameObject.name });
                }
                case "fov":
                    if (parts.Length < 3 || !TryFloat(parts[2], out float fov)) return Fail("usage: camera fov <degrees>");
                    EnsureTestCamera().fieldOfView = Mathf.Clamp(fov, 5f, 150f);
                    return Ok();
                default:
                    return Fail("usage: camera pos|lookat|follow|fov|off ...");
            }
        }

        private static GNPC FindNpc(string key)
        {
            var npcs = Plugin.SpawnedGNPCs_GNPCType.Where(n => n != null).ToList();
            if (int.TryParse(key, out int index)) return index >= 0 && index < npcs.Count ? npcs[index] : null;
            return npcs.FirstOrDefault(n => string.Equals(n.GetType().Name, key, StringComparison.OrdinalIgnoreCase))
                ?? npcs.FirstOrDefault(n => n.gameObject.name.IndexOf(key, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        // the "is he actually looking at me" report.
        private static JObject Gaze(string[] parts)
        {
            var eye = Camera.main;
            var player = GNPC.GlobalGorillaTransform;
            var list = new JArray();
            foreach (var actor in FindObjectsByType<Studio.StudioActor>(FindObjectsSortMode.None))
            {
                if (parts.Length > 1 && actor.name.IndexOf(parts[1], StringComparison.OrdinalIgnoreCase) < 0) continue;
                Vector3 from = actor.EyePosition(), head = actor.HeadDirection3D();
                var animator = actor.Animator;
                var o = new JObject
                {
                    ["name"] = actor.name, ["position"] = Vec(actor.transform.position), ["yaw"] = Math.Round(actor.transform.eulerAngles.y, 1),
                    ["eyes"] = Vec(from), ["head"] = Vec(head), ["view_target"] = Vec(actor.ViewTarget),
                    ["look_target"] = actor.LookTarget ? actor.LookTarget.name : null, ["blinks"] = actor.Blinks,
                    ["sequence"] = animator.Current?.name, ["cycle"] = Math.Round(animator.Cycle, 3),
                    ["layers"] = new JArray(animator.Layers.Select(l => $"{animator.Library.Sequences[l.sequence].name} {l.cycle:0.00} x{l.Weight:0.00}")),
                    ["pose"] = new JArray(animator.Library.PoseParams.Select((p, i) => (p.name, value: animator.GetPoseParameter(i)))
                        .Where(p => Mathf.Abs(p.value) > .5f).Select(p => $"{p.name} {p.value:0.0}")),
                };
                if (eye)
                {
                    Vector3 to = eye.transform.position - from;
                    o["camera_distance"] = Math.Round(to.magnitude, 3);
                    o["head_off_camera"] = Math.Round(Vector3.Angle(head, to), 1);
                    o["eyes_off_camera"] = Math.Round(Vector3.Angle(actor.ViewTarget - from, to), 1);
                }
                if (actor.Lip)
                {
                    var flexes = new JArray();
                    for (int i = 0; i < actor.Lip.Mixed.Length; i++)
                        if (Mathf.Abs(actor.Lip.Mixed[i]) > .05f) flexes.Add($"{Choreo.SourceTables.Controllers[i].Name} {actor.Lip.Mixed[i]:0.00}");
                    o["face"] = flexes;
                    o["voice"] = actor.Lip.audioSource && actor.Lip.audioSource.isPlaying && actor.Lip.clip ? actor.Lip.clip.name : null;
                    o["gaze_override"] = actor.Lip.gazeTarget ? actor.Lip.gazeTarget.name : null;
                }
                list.Add(o);
            }
            return Ok(new JObject
            {
                ["camera"] = eye ? Vec(eye.transform.position) : null, ["camera_forward"] = eye ? Vec(eye.transform.forward) : null,
                ["player"] = player ? Vec(player.position) : null, ["actors"] = list,
            });
        }

        private static void UpdateFollow(bool snap)
        {
            if (testCamera == null || !testCamera.enabled || followTarget == null) return;
            Vector3 target = followTarget.position;
            Vector3 back = -followTarget.forward; back.y = 0f;
            if (back.sqrMagnitude < 1e-4f) back = Vector3.back;
            Vector3 want = target + back.normalized * followDistance + Vector3.up * followHeight;

            Vector3 eye = target + Vector3.up * 1.5f;
            Vector3 toCam = want - eye;
            float dist = toCam.magnitude;
            if (dist > 0.01f)
            {
                var hits = Physics.SphereCastAll(eye, 0.3f, toCam / dist, dist, AirPatrol.DefaultMask, QueryTriggerInteraction.Ignore);
                float nearest = dist;
                foreach (var h in hits)
                {
                    if (h.transform.IsChildOf(followTarget)) continue;
                    var body = h.collider.attachedRigidbody;
                    if (body != null && !body.isKinematic) continue;
                    if (h.distance > 0f && h.distance < nearest) nearest = h.distance;
                }
                if (nearest < dist) want = eye + toCam / dist * Mathf.Max(nearest - 0.5f, 1f);
            }

            var t = testCamera.transform;
            t.position = snap ? want : Vector3.Lerp(t.position, want, 1f - Mathf.Exp(-3f * Time.unscaledDeltaTime));
            t.rotation = Quaternion.LookRotation(eye - t.position);
        }

        private void LateUpdate()
        {
            UpdateFollow(false);
        }

        private static byte[] RenderCamera(Camera camera, int width, int height)
        {
            var rt = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
            var previous = RenderTexture.active;
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                var previousTarget = camera.targetTexture;
                var previousEye = camera.stereoTargetEye;
                camera.stereoTargetEye = StereoTargetEyeMask.None;
                camera.targetTexture = rt;
                try { camera.Render(); }
                finally { camera.targetTexture = previousTarget; camera.stereoTargetEye = previousEye; }
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply();
                return tex.EncodeToPNG();
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
                Destroy(tex);
            }
        }

        #endregion

        #region Script

        private IEnumerator RunScript(string path)
        {
            path = Path.GetFullPath(path);
            string outPath = Path.GetFullPath(GetArg("-gphys-test-out") ?? path + ".results.jsonl");
            bool exit = HasFlag("-gphys-test-exit");

            if (!File.Exists(path))
            {
                Log.Error($"[TestMode] Script not found: {path}");
                if (exit) Application.Quit(2);
                yield break;
            }

            while (!Ready) yield return null;
            Log.Info($"[TestMode] Running test script {path}");

            Directory.CreateDirectory(Path.GetDirectoryName(outPath));
            using (var output = new StreamWriter(outPath, false, new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" })
            {
                int lineNo = 0;
                foreach (string raw in File.ReadAllLines(path))
                {
                    lineNo++;
                    string line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#") || line.StartsWith("//")) continue;
                    if (line.StartsWith("enable ", StringComparison.OrdinalIgnoreCase) && !line.Contains("window") && !line.Contains("audio"))
                        continue;

                    if (line.StartsWith("quit", StringComparison.OrdinalIgnoreCase))
                    {
                        WriteSummary(output);
                        Log.Info($"[TestMode] Script finished with {failures} failed line(s); results in {outPath}");
                        if (exit) { Application.Quit(failures > 0 ? 1 : 0); yield break; }
                    }

                    JObject result = null;
                    yield return Execute(line, r => result = r);
                    result["line"] = lineNo;
                    result["command"] = line;
                    if (result["ok"]?.Value<bool>() != true)
                    {
                        failures++;
                        Log.Warn($"[TestMode] Line {lineNo} failed: {line} -> {result["error"]}");
                    }
                    output.WriteLine(result.ToString(Newtonsoft.Json.Formatting.None));
                    if (line.StartsWith("quit", StringComparison.OrdinalIgnoreCase)) yield break;
                }

                WriteSummary(output);
            }

            Log.Info($"[TestMode] Script finished with {failures} failed line(s); results in {outPath}");
            if (exit) Application.Quit(failures > 0 ? 1 : 0);
        }

        private void WriteSummary(StreamWriter output)
        {
            var summary = Status();
            summary["summary"] = true;
            summary["failures"] = failures;
            summary["passed"] = failures == 0;
            output.WriteLine(summary.ToString(Newtonsoft.Json.Formatting.None));
        }

        #endregion

        #region Helpers

        private static string[] Tokenize(string line)
        {
            var parts = new List<string>();
            var sb = new StringBuilder();
            bool quoted = false;
            foreach (char ch in line.Trim())
            {
                if (ch == '"') { quoted = !quoted; continue; }
                if (char.IsWhiteSpace(ch) && !quoted)
                {
                    if (sb.Length > 0) { parts.Add(sb.ToString()); sb.Clear(); }
                    continue;
                }
                sb.Append(ch);
            }
            if (sb.Length > 0) parts.Add(sb.ToString());
            return parts.ToArray();
        }

        private static bool TryFloat(string s, out float value) =>
            float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out value);

        private static bool TryVec(string[] parts, int start, out Vector3 v)
        {
            v = default;
            if (parts.Length < start + 3) return false;
            if (!TryFloat(parts[start], out float x) || !TryFloat(parts[start + 1], out float y) || !TryFloat(parts[start + 2], out float z)) return false;
            v = new Vector3(x, y, z);
            return true;
        }

        private static JArray Vec(Vector3 v) => new JArray(Math.Round(v.x, 2), Math.Round(v.y, 2), Math.Round(v.z, 2));

        #endregion
    }
}
