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

using GorillaLocomotion;
using GPhys.Abstracts;
using GPhys.PhysNetwork;
using GPhys.Types.Objects;
using MoonSharp.Interpreter;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GPhys.Types.Lua
{
    internal static class GLuaLibrary
    {
        const string PRELUDE = @"
Vector = Vector3
loadstring = load
unpack = unpack or table.unpack
bit = bit or bit32

function istable(v) return type(v) == 'table' end
function isfunction(v) return type(v) == 'function' end
function isnumber(v) return type(v) == 'number' end
function isstring(v) return type(v) == 'string' end
function isbool(v) return type(v) == 'boolean' end

function math.Clamp(v, lo, hi) return math.min(math.max(v, lo), hi) end
function math.Round(v, places) local m = 10 ^ (places or 0) return math.floor(v * m + .5) / m end
function math.Rand(lo, hi) return lo + math.random() * (hi - lo) end
function math.Approach(v, goal, step) step = math.abs(step) if v < goal then return math.min(v + step, goal) end return math.max(v - step, goal) end
function math.Remap(v, a, b, c, d) return c + (v - a) * (d - c) / (b - a) end
function math.Sign(v) return v > 0 and 1 or v < 0 and -1 or 0 end
function math.Chance(percent) return math.random() * 100 < percent end
function Angle(pitch, yaw, roll) return Quaternion.Euler(pitch or 0, yaw or 0, roll or 0) end
function ColorRGB(r, g, b, a) return Color(r / 255, g / 255, b / 255, (a or 255) / 255) end
function tobool(v) return not (v == nil or v == false or v == 0 or v == '' or v == '0' or v == 'false') end

wait = coroutine.yield
function async(fn, ...)
    local co = coroutine.create(fn)
    local function step(...)
        local ok, pause = coroutine.resume(co, ...)
        if not ok then error(pause, 0) end
        if coroutine.status(co) ~= 'dead' then timer.Simple(tonumber(pause) or 0, step) end
    end
    step(...)
    return co
end
function Lerp(t, a, b) return a + (b - a) * t end

function table.Count(t) local n = 0 for _ in pairs(t) do n = n + 1 end return n end
function table.IsEmpty(t) return next(t) == nil end
function table.HasValue(t, v) for _, x in pairs(t) do if x == v then return true end end return false end
function table.Random(t) local n = math.random(table.Count(t)) for k, v in pairs(t) do n = n - 1 if n == 0 then return v, k end end end
function table.Copy(t, seen)
    seen = seen or {}
    if seen[t] then return seen[t] end
    local c = {}
    seen[t] = c
    for k, v in pairs(t) do c[k] = type(v) == 'table' and table.Copy(v, seen) or v end
    return c
end

function table.Empty(t) for k in pairs(t) do t[k] = nil end end
function table.Add(t, more) for _, v in ipairs(more) do t[#t + 1] = v end return t end
function table.Merge(t, more) for k, v in pairs(more) do if type(v) == 'table' and type(t[k]) == 'table' then table.Merge(t[k], v) else t[k] = v end end return t end
function table.GetKeys(t) local out = {} for k in pairs(t) do out[#out + 1] = k end return out end
function table.KeyFromValue(t, v) for k, x in pairs(t) do if x == v then return k end end end
function table.RemoveByValue(t, v) for i, x in ipairs(t) do if x == v then table.remove(t, i) return i end end return false end
function table.Reverse(t) local out = {} for i = #t, 1, -1 do out[#out + 1] = t[i] end return out end
function table.Shuffle(t) for i = #t, 2, -1 do local j = math.random(i) t[i], t[j] = t[j], t[i] end return t end
function table.Filter(t, fn) local out = {} for _, v in ipairs(t) do if fn(v) then out[#out + 1] = v end end return out end
function table.Map(t, fn) local out = {} for i, v in ipairs(t) do out[i] = fn(v) end return out end
function SortedPairs(t, desc)
    local keys, i = table.GetKeys(t), 0
    table.sort(keys, function(a, b)
        if type(a) ~= type(b) then a, b = type(a), type(b) elseif type(a) ~= 'number' then a, b = tostring(a), tostring(b) end
        if desc then return a > b end
        return a < b
    end)
    return function() i = i + 1 if keys[i] ~= nil then return keys[i], t[keys[i]] end end
end

function string.Trim(s) return (s:gsub('^%s+', ''):gsub('%s+$', '')) end
function string.Replace(s, find, with) return table.concat(string.Explode(find, s), with) end
function string.Left(s, n) return n > 0 and s:sub(1, n) or '' end
function string.Right(s, n) return n > 0 and s:sub(-n) or '' end
function string.Implode(sep, t) return table.concat(t, sep) end
function string.FormatTime(seconds) seconds = math.max(0, math.floor(seconds)) return string.format('%02d:%02d', math.floor(seconds / 60), seconds % 60) end
function string.StartWith(s, a) return s:sub(1, #a) == a end
function string.EndsWith(s, a) return a == '' or s:sub(-#a) == a end
function string.Explode(sep, s)
    local out, at = {}, 1
    if sep == '' then for i = 1, #s do out[i] = s:sub(i, i) end return out end
    while true do
        local from, to = s:find(sep, at, true)
        if not from then out[#out + 1] = s:sub(at) return out end
        out[#out + 1] = s:sub(at, from - 1)
        at = to + 1
    end
end
string.StartsWith = string.StartWith
string.Split = function(s, sep) return string.Explode(sep, s) end

function PrintTable(t, indent, seen)
    indent, seen = indent or '', seen or {}
    if seen[t] then return end
    seen[t] = true
    for k, v in pairs(t) do
        if type(v) == 'table' then print(indent .. tostring(k) .. ':') PrintTable(v, indent .. '    ', seen)
        else print(indent .. tostring(k) .. ' = ' .. tostring(v)) end
    end
end

util.TableToJSON = json.serialize
util.JSONToTable = json.parse
";

        static readonly string[] Unwanted = { "dofile", "dofilesafe", "loadfile", "loadfilesafe", "__require_clr_impl", "loadsafe", "requiresafe", "package", "dynamic" };

        internal static void Install(GLuaAddon addon)
        {
            var script = addon.Script;
            var globals = script.Globals;
            script.Options.ScriptLoader = new MoonSharp.Interpreter.Loaders.InvalidScriptLoader("gphys");
            foreach (string name in Unwanted) globals.Remove(name);

            void Function(string name, Func<CallbackArguments, DynValue> run) => globals[name] = DynValue.NewCallback((_, args) => run(args) ?? DynValue.Nil, name);
            string Text(CallbackArguments args, int i) => args.AsType(i, "text", DataType.String).String;

            Function("print", args => { GLua.Print(string.Join("\t", args.GetArray().Select(addon.Describe))); return null; });
            Function("include", args => addon.Include(Text(args, 0)));
            Function("using", args => addon.Using(Text(args, 0)));
            Function("require", args => addon.Require(Text(args, 0)));
            Function("IsValid", args => DynValue.NewBoolean(IsValid(args[0])));
            Function("CurTime", _ => DynValue.NewNumber(Time.timeAsDouble));
            Function("RealTime", _ => DynValue.NewNumber(Time.realtimeSinceStartupAsDouble));
            Function("FrameTime", _ => DynValue.NewNumber(Time.deltaTime));
            Function("ScrW", _ => DynValue.NewNumber(Screen.width));
            Function("ScrH", _ => DynValue.NewNumber(Screen.height));
            Function("LocalPlayer", _ => addon.ToLua(GLuaPlayer.Local));
            Function("CreateConVar", args => addon.ToLua(GConsole.ConVar.Find(Text(args, 0)) ??
                new GConsole.ConVar(CleanName(Text(args, 0)), args[1].CastToString() ?? "", args[2].CastToString() ?? "")));
            Function("GetConVar", args => addon.ToLua(GConsole.ConVar.Find(Text(args, 0))));
            Function("RunConsoleCommand", args =>
            {
                string name = Text(args, 0);
                if (name.StartsWith("lua_", StringComparison.OrdinalIgnoreCase)) throw new ScriptRuntimeException($"addons cant use {name}");
                GConsole.Instance.OnCommandEntered(string.Join(" ", args.GetArray().Select(a =>
                    { string text = (a.CastToString() ?? "").Replace("\"", "").Replace("\n", " "); return text.Contains(' ') ? $"\"{text}\"" : text; })));
                return null;
            });
            Function("ReferenceNamespace", args =>
            {
                string space = Text(args, 0);
                if (!GLuaTypes.NamespaceExists(space)) throw new ScriptRuntimeException($"{space} doesnt exist");
                if (!addon.Namespaces.Contains(space)) addon.Namespaces.Add(space);
                return null;
            });
            Function("ReferenceLua", args => addon.Include(Text(args, 0)));

            foreach (var (name, key) in GLuaNPC.Keys) globals[name] = (int)key;
            globals["hook"] = new HookLibrary(addon);
            globals["timer"] = new TimerLibrary(addon);
            globals["concommand"] = new CommandLibrary(addon);
            globals["file"] = new FileLibrary();
            globals["ents"] = new EntityLibrary();
            globals["assets"] = addon.Assets;
            globals["effects"] = addon.Effects = new GLuaEffects(addon);
            globals["sound"] = new GLuaSounds(addon);
            var players = new Table(script);
            players["GetAll"] = DynValue.NewCallback((_, _) => DynValue.FromObject(script, GLuaGorilla.All().ToArray()), "GetAll");
            globals["player"] = players;
            globals["scripted_ents"] = new ScriptedEntityLibrary(addon);
            var weapons = new Table(script);
            weapons["Register"] = DynValue.NewCallback((_, args) =>
            {
                var about = args.AsType(0, "weapons.Register", DataType.Table).Table;
                addon.Entities[GLuaWeapon.PREFIX + CleanName(args.AsType(1, "weapons.Register", DataType.String).String)] = about;
                return DynValue.Nil;
            }, "Register");
            globals["weapons"] = weapons;
            globals["gphys"] = new GPhysLibrary(addon);
            globals["input"] = new InputLibrary();
            globals["draw"] = new DrawLibrary();
            var util = new Table(script);
            var trace = new UtilLibrary();
            util["TraceLine"] = DynValue.NewCallback((_, args) => trace.TraceLine(script, args), "TraceLine");
            util["TraceSphere"] = DynValue.NewCallback((_, args) => trace.TraceSphere(script, args), "TraceSphere");
            util["GroundAt"] = DynValue.NewCallback((_, args) => trace.GroundAt(script, args), "GroundAt");
            util["CanSee"] = DynValue.NewCallback((_, args) => trace.CanSee(script, args), "CanSee");
            globals["util"] = util;

            var meta = new Table(script);
            meta["__index"] = DynValue.NewCallback((_, args) => addon.LookUp(null, args[1]));
            globals.MetaTable = meta;
            script.DoString(PRELUDE, null, "gphys");
        }

        static bool IsValid(DynValue value)
        {
            if (value == null || value.IsNil() || value.Type == DataType.Void) return false;
            if (value.Type == DataType.Table && value.Table.Get("Entity") is { Type: DataType.UserData } entity) return IsValid(entity);
            if (value.Type == DataType.UserData && value.UserData.Object is GLuaGorilla gorilla) return gorilla.IsValid();
            return value.Type != DataType.UserData || value.UserData.Object is not UnityEngine.Object unity || unity;
        }

        internal static string CleanName(string name)
        {
            if (string.IsNullOrWhiteSpace(name) || name.Length > 48 || !Regex.IsMatch(name, @"^[\w .'-]+$"))
                throw new ScriptRuntimeException($"'{name}' isnt a usable name, stick to letters, numbers, spaces and _-.'");
            return name.Trim();
        }

        internal static GameObject ObjectOf(object thing)
        {
            var found = thing switch
            {
                GameObject go => go,
                Component component => component ? component.gameObject : null,
                GLuaGorilla gorilla => gorilla.Rig ? gorilla.Rig.gameObject : null,
                GLuaPlayer => GorillaTagger.Instance ? GorillaTagger.Instance.gameObject : null,
                Table table when table.Get("Entity").UserData?.Object is GameObject body => body,
                _ => null
            };
            return found ? found : throw new ScriptRuntimeException("expected something in the world, that one is gone or was never there");
        }

        internal sealed class HookLibrary
        {
            readonly GLuaAddon addon;
            internal HookLibrary(GLuaAddon addon) => this.addon = addon;
            public void Add(string name, object id, Closure function)
            {
                if (name == null || function == null) throw new ScriptRuntimeException("hook.Add needs a hook name, an id and a function");
                GLua.AddHook(name, id?.ToString() ?? "", DynValue.NewClosure(function), addon);
            }
            public void Remove(string name, object id) => GLua.RemoveHook(name, id?.ToString() ?? "", addon);
            public DynValue Run(string name, params DynValue[] args) => addon.ToLua(GLua.RunHook(name, args.Cast<object>().ToArray()));
            public DynValue Call(string name, params DynValue[] args) => Run(name, args);
        }

        internal sealed class TimerLibrary
        {
            readonly GLuaAddon addon;
            internal TimerLibrary(GLuaAddon addon) => this.addon = addon;
            GLuaAddon.Timer Find(object name) => addon.Timers.Find(t => t.Name == name?.ToString());
            public void Simple(double delay, Closure function) => Start("", delay, 1, function);
            public void Create(object name, double delay, int repeats, Closure function)
            {
                Remove(name);
                Start(name?.ToString() ?? "", delay, repeats, function);
            }
            void Start(string name, double delay, int repeats, Closure function)
            {
                if (function == null) throw new ScriptRuntimeException("a timer needs a function");
                delay = double.IsNaN(delay) ? 0 : Math.Max(0, delay);
                addon.Timers.Add(new GLuaAddon.Timer { Name = name, Delay = delay, Next = addon.Clock + delay, Repeats = Math.Max(0, repeats), Function = DynValue.NewClosure(function) });
            }
            public bool Exists(object name) => Find(name) != null;
            public void Remove(object name) => addon.Timers.RemoveAll(t => t.Name.Length > 0 && t.Name == name?.ToString());
            public double TimeLeft(object name) => Find(name) is { } t ? t.Paused ? t.Left : t.Next - addon.Clock : 0;
            public void Pause(object name) { if (Find(name) is { Paused: false } t) { t.Left = t.Next - addon.Clock; t.Paused = true; } }
            public void UnPause(object name) { if (Find(name) is { Paused: true } t) { t.Next = addon.Clock + t.Left; t.Paused = false; } }
        }

        internal sealed class CommandLibrary
        {
            readonly GLuaAddon addon;
            internal CommandLibrary(GLuaAddon addon) => this.addon = addon;
            public void Add(string name, Closure function)
            {
                if (function == null || string.IsNullOrWhiteSpace(name) || name.Contains(' ')) throw new ScriptRuntimeException("concommand.Add needs a name without spaces and a function");
                addon.AddCommand(name, DynValue.NewClosure(function));
            }
            public void Remove(string name) => addon.RemoveCommand(name);
        }

        internal sealed class FileLibrary
        {
            const int BIGGEST = 1024 * 1024;
            static string Folder => Path.Combine(BepInEx.Paths.PluginPath, "GPhysPlugins", "data");
            static string Resolve(string name)
            {
                string folder = Path.GetFullPath(Folder), full;
                try { full = Path.GetFullPath(Path.Combine(folder, name ?? "")); }
                catch (Exception e) when (e is ArgumentException || e is NotSupportedException || e is PathTooLongException) { throw new ScriptRuntimeException($"bad file name '{name}'"); }
                string kind = Path.GetExtension(full).ToLowerInvariant();
                if (!full.StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) || (kind != ".txt" && kind != ".json") || full.IndexOf(':', 2) >= 0)
                    throw new ScriptRuntimeException($"'{name}' has to be a .txt or .json inside the data folder");
                return full;
            }
            public bool Exists(string name) => File.Exists(Resolve(name));
            public string Read(string name) => Resolve(name) is { } path && File.Exists(path) ? File.ReadAllText(path) : null;
            public void Write(string name, string text)
            {
                string path = Resolve(name);
                if ((text ?? "").Length > BIGGEST) throw new ScriptRuntimeException("thats over a megabyte, no");
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, text ?? "");
            }
            public void Append(string name, string text) => Write(name, Read(name) + text);
            public void Delete(string name) { if (Resolve(name) is { } path && File.Exists(path)) File.Delete(path); }
        }

        internal sealed class UtilLibrary
        {
            internal DynValue TraceLine(Script script, CallbackArguments args)
            {
                DynValue from = args[0], to = args[1], filter = args[2];
                if (from.Type == DataType.Table)
                {
                    var asked = from.Table;
                    from = asked.Get("start");
                    to = asked.Get("endpos");
                    filter = asked.Get("filter");
                }
                if (from.UserData?.Object is not Vector3 a || to.UserData?.Object is not Vector3 b) throw new ScriptRuntimeException("util.TraceLine needs a start and an end");
                return Trace(script, a, b, Ignore(filter));
            }

            static Vector3 Point(CallbackArguments args, int i, string who) => args[i].UserData?.Object is Vector3 at ? at : throw new ScriptRuntimeException($"{who} needs a position there (number {i + 1})");
            static GameObject[] Ignore(DynValue filter) => filter.Type == DataType.Table && filter.Table.Get("Entity").IsNil() ? filter.Table.Values.Select(v => ObjectOf(v.ToObject())).ToArray()
                : filter.IsNil() || filter.Type == DataType.Void ? Array.Empty<GameObject>() : new[] { ObjectOf(filter.ToObject()) };

            internal DynValue TraceSphere(Script script, CallbackArguments args) =>
                Trace(script, Point(args, 0, "util.TraceSphere"), Point(args, 1, "util.TraceSphere"), out _, Mathf.Clamp((float)(args[2].CastToNumber() ?? .1), 0f, 100f), Ignore(args[3]));

            internal DynValue GroundAt(Script script, CallbackArguments args)
            {
                Vector3 at = Point(args, 0, "util.GroundAt");
                Trace(script, at + Vector3.up * .05f, at + Vector3.down * 1000f, out var hit, Ignore(args[1]));
                return hit.collider ? DynValue.FromObject(script, hit.point) : DynValue.Nil;
            }

            internal DynValue CanSee(Script script, CallbackArguments args)
            {
                Trace(script, Point(args, 0, "util.CanSee"), Point(args, 1, "util.CanSee"), out var hit, Ignore(args[2]));
                return DynValue.NewBoolean(!hit.collider);
            }

            internal static DynValue Trace(Script script, Vector3 from, Vector3 to, params GameObject[] ignore) => Trace(script, from, to, out _, ignore);

            internal static DynValue Trace(Script script, Vector3 from, Vector3 to, out RaycastHit best, params GameObject[] ignore) => Trace(script, from, to, out best, 0f, ignore);

            static DynValue Trace(Script script, Vector3 from, Vector3 to, out RaycastHit best, float radius, GameObject[] ignore)
            {
                Vector3 way = to - from;
                float length = way.magnitude;
                best = default;
                bool hit = false;
                if (length > 0f)
                    foreach (var found in radius > 0f ? Physics.SphereCastAll(from, radius, way / length, length, ~0, QueryTriggerInteraction.Ignore)
                        : Physics.RaycastAll(from, way / length, length, ~0, QueryTriggerInteraction.Ignore))
                        if ((!hit || found.distance < best.distance) && !ignore.Any(o => o && found.transform.IsChildOf(o.transform)))
                        {
                            best = found;
                            hit = true;
                        }
                var result = new Table(script);
                result["Hit"] = hit;
                result["StartPos"] = from;
                if (hit && radius > 0f && best.distance <= 0f) best.point = from;
                result["HitPos"] = hit ? best.point : to;
                result["HitNormal"] = hit ? best.normal : Vector3.zero;
                result["Fraction"] = hit ? best.distance / length : 1f;
                result["Distance"] = hit ? best.distance : length;
                if (hit)
                {
                    var npc = best.collider.GetComponentInParent<GNPC>();
                    result["Entity"] = npc ? npc.gameObject : best.rigidbody ? best.rigidbody.gameObject : best.collider.gameObject;
                    result["Collider"] = best.collider;
                    if (npc) result["NPC"] = npc;
                }
                return DynValue.NewTable(result);
            }
        }

        internal sealed class EntityLibrary
        {
            static IEnumerable<GameObject> All => Plugin.Instance.createdObjects.Where(o => o);
            public GameObject[] GetAll() => All.ToArray();
            public GNPC[] GetNPCs() => Plugin.EmulateFindGNPC().Where(n => n && !n.IsDead).ToArray();
            public GameObject[] FindByClass(string name)
            {
                var pattern = new Regex("^" + Regex.Escape(name ?? "").Replace("\\*", ".*") + "$", RegexOptions.IgnoreCase);
                return All.Where(o => pattern.IsMatch(o.name.Replace("(Clone)", "").Trim())).ToArray();
            }
            public GameObject[] FindInSphere(Vector3 at, float radius) => Physics.OverlapSphere(at, radius, ~0, QueryTriggerInteraction.Ignore)
                .Select(c => c.GetComponentInParent<GNPC>() is { } npc && npc ? npc.gameObject : c.attachedRigidbody ? c.attachedRigidbody.gameObject : null)
                .Where(o => o).Distinct().ToArray();
            public GameObject[] GetProps() => All.Where(o => !o.GetComponentInParent<GNPC>() && o.GetComponentInChildren<Rigidbody>()).ToArray();
            public GameObject[] FindInBox(Vector3 a, Vector3 b)
            {
                var box = new Bounds((a + b) * .5f, new Vector3(Mathf.Abs(a.x - b.x), Mathf.Abs(a.y - b.y), Mathf.Abs(a.z - b.z)));
                return Physics.OverlapBox(box.center, box.extents, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)
                    .Select(c => c.GetComponentInParent<GNPC>() is { } npc && npc ? npc.gameObject : c.attachedRigidbody ? c.attachedRigidbody.gameObject : null)
                    .Where(o => o).Distinct().ToArray();
            }
            public GameObject[] FindInCone(Vector3 at, Vector3 way, float radius, float degrees) =>
                FindInSphere(at, radius).Where(o => Vector3.Angle(way, o.transform.position - at) <= degrees).ToArray();
            public GNPC GetNearestNPC(Vector3 at, float radius = 1000f, object ignore = null)
            {
                var skip = ignore == null ? null : ObjectOf(ignore);
                return GetNPCs().Where(n => n.gameObject != skip && (n.transform.position - at).sqrMagnitude <= radius * radius)
                    .OrderBy(n => (n.transform.position - at).sqrMagnitude).FirstOrDefault();
            }
            public GameObject Create(string name, Vector3 at) => Spawn(name, at, Quaternion.identity);
            public GameObject Create(string name, Vector3 at, Quaternion turn) => Spawn(name, at, turn);
            internal static GameObject Spawn(string name, Vector3 at, Quaternion turn)
            {
                var made = Plugin.Instance.SpawnObjectWithName(name, at, turn, allowApproximateName: false);
                return made ? made : throw new ScriptRuntimeException($"nothing called '{name}' to spawn, gphys.GetSpawnables() has them all");
            }
        }

        internal sealed class ScriptedEntityLibrary
        {
            readonly GLuaAddon addon;
            internal ScriptedEntityLibrary(GLuaAddon addon) => this.addon = addon;
            public void Register(Table entity, string name)
            {
                if (entity == null) throw new ScriptRuntimeException("scripted_ents.Register needs the table and a name");
                name = CleanName(name);
                addon.Entities[name] = entity;
                GPhysLibrary.Add(addon, name, (at, turn) => GLuaBody.Spawn(addon, name, at, turn));
            }
        }

        internal sealed class GPhysLibrary
        {
            readonly GLuaAddon addon;
            internal GPhysLibrary(GLuaAddon addon) => this.addon = addon;

            internal static void Add(GLuaAddon addon, string name, Func<Vector3, Quaternion, GameObject> make)
            {
                if (Plugin.Instance.customSpawnables.ContainsKey(name) && !addon.Spawnables.Contains(name))
                    throw new ScriptRuntimeException($"another addon already has something called '{name}'");
                if (!addon.Spawnables.Contains(name)) addon.Spawnables.Add(name);
                Plugin.Instance.RegisterCustomSpawnable(name, (at, turn) =>
                {
                    if (!GLua.Allowed) return null;
                    var made = make(at, turn);
                    if (made && !Plugin.Instance.createdObjects.Contains(made)) Plugin.Instance.createdObjects.Add(made);
                    return made;
                });
            }

            public void AddSpawnable(string name, Closure function)
            {
                name = CleanName(name);
                var run = DynValue.NewClosure(function ?? throw new ScriptRuntimeException("gphys.AddSpawnable needs a function"));
                Add(addon, name, (at, turn) =>
                {
                    var made = addon.Invoke(run, $"spawning {name}", addon.ToLua(at), addon.ToLua(turn));
                    if (made == null || made.IsNil() || made.Type == DataType.Void) return null;
                    try { return ObjectOf(made.ToObject()); }
                    catch (ScriptRuntimeException e) { GLua.Print($"[Lua] {name}: {e.Message}", GConsole.LogLevel.Error); return null; }
                });
            }

            public GameObject Spawn(string name, Vector3 at) => EntityLibrary.Spawn(name, at, Quaternion.identity);
            public GameObject Spawn(string name, Vector3 at, Quaternion turn) => EntityLibrary.Spawn(name, at, turn);
            public string[] GetSpawnables() => Plugin.Instance.allPrefabs.Where(p => p?.Prefab).Select(p => p.Prefab.name.Trim())
                .Concat(Plugin.Instance.customSpawnables.Keys).Distinct().OrderBy(n => n).ToArray();

            public void Remove(object thing) => UnityEngine.Object.Destroy(ObjectOf(thing));
            public void Damage(object thing, float amount, string attacker = "Lua")
            {
                if (thing is GLuaPlayer player) player.TakeDamage(amount, attacker);
                else if (ObjectOf(thing).GetComponentInParent<GNPC>() is { } npc && npc) npc.TakeDamage(amount, attacker);
            }
            static bool blasting;
            public string[] GetExplosions() => ExplosionLibrary.Instance.GetExplosionNames().OrderBy(n => n).ToArray();
            public void Explode(Vector3 at, Table options = null)
            {
                var read = new GLuaOptions(options, "gphys.Explode", "Damage", "Radius", "Force", "HurtPlayer", "HurtNPCs", "Gib", "EarRing", "Ignore", "Delay", "Type", "Effect", "Sound", "Volume", "Owner");
                string type = read.Text("Type") ?? "Default";
                var usual = ExplosionLibrary.Instance.GetExplosionData(type) ?? throw new ScriptRuntimeException($"no explosion called '{type}', gphys.GetExplosions() has them all");
                var data = usual.WithDamage(read.Number("Damage", usual.DamageAmount, 0f, 1e6f));
                data.ExplosionRadius = read.Number("Radius", usual.ExplosionRadius, .1f, Mathf.Max(200f, usual.ExplosionRadius));
                data.ExplosionForce = read.Number("Force", usual.ExplosionForce, -1e5f, 1e5f);
                data.DamagePlayer = read.Flag("HurtPlayer", usual.DamagePlayer);
                data.IsLethal = read.Flag("Gib", usual.IsLethal && !read.Has("Damage"));
                data.earRing = read.Flag("EarRing", usual.earRing);
                data.AudioVolume = read.Number("Volume", usual.AudioVolume, 0f, 1f);
                if (read.Has("Ignore")) data.IgnoreColliders = read.Things("Ignore").SelectMany(o => o.GetComponentsInChildren<Collider>()).ToList();
                if (read.Has("Sound")) data.BoomSFX = new[] { addon.Assets.Clip(read.Thing("Sound")) };
                if (read.Text("Effect") is { } effect)
                {
                    data.HL2Effect = ExplosionLibrary.HL2Visual.None;
                    data.ParticlePrefab = null;
                    data.SourceEffect = null;
                    if (effect != "none")
                    {
                        if (SourceEffects.Ready && !SourceEffects.Has(effect)) throw new ScriptRuntimeException($"no effect called '{effect}', effects.GetAll() has them all");
                        data.SourceEffect = effect;
                    }
                }
                var owner = read.Has("Owner") ? ObjectOf(read.Thing("Owner")).GetComponentInParent<GNPC>() : null;
                bool npcs = read.Flag("HurtNPCs", true) && (data.DamageAmount > 0f || data.IsLethal);
                float delay = read.Number("Delay", 0f, 0f, 3600f);
                if (delay > 0f) Later(delay, () => Blast(data, at, npcs, owner));
                else Blast(data, at, npcs, owner);
            }

            void Later(double delay, Action run) => addon.Timers.Add(new GLuaAddon.Timer
            {
                Name = "", Delay = delay, Next = addon.Clock + delay, Repeats = 1,
                Function = DynValue.NewCallback((_, _) => { run(); return DynValue.Nil; })
            });

            internal void Blast(ExplosionLibrary.ExplosionData data, Vector3 at, bool npcs, GNPC owner)
            {
                if (blasting) { Later(.001, () => Blast(data, at, npcs, owner)); return; }
                blasting = true;
                try { ExplosionLibrary.Instance.Explode(data, at, owner ? owner : null, npcs); }
                finally { blasting = false; }
            }

            public void Freeze(object thing, bool on = true)
            {
                foreach (var rb in ObjectOf(thing).GetComponentsInChildren<Rigidbody>()) rb.isKinematic = on;
            }
            public void Push(object thing, Vector3 speed)
            {
                if (thing is GLuaPlayer player) { player.SetVelocity(player.GetVelocity() + speed); return; }
                foreach (var rb in ObjectOf(thing).GetComponentsInChildren<Rigidbody>()) if (!rb.isKinematic) rb.AddForce(speed, ForceMode.VelocityChange);
            }
            public FixedJoint Weld(object a, object b = null, float breakForce = 0f)
            {
                var first = Body(a);
                var second = b == null ? null : Body(b);
                if (first == second) throw new ScriptRuntimeException("you cant weld something to itself");
                var joint = first.gameObject.AddComponent<FixedJoint>();
                joint.connectedBody = second;
                if (breakForce > 0f) joint.breakForce = breakForce;
                return joint;
                static Rigidbody Body(object thing) => ObjectOf(thing).GetComponentInParent<Rigidbody>() is { } rb && rb ? rb : throw new ScriptRuntimeException("it needs a Rigidbody for that");
            }
            public void NoCollide(object a, object b, bool on = true)
            {
                var others = ObjectOf(b).GetComponentsInChildren<Collider>();
                foreach (var one in ObjectOf(a).GetComponentsInChildren<Collider>())
                    foreach (var other in others) if (one != other) Physics.IgnoreCollision(one, other, on);
            }
            static GameObject Burnable(object thing)
            {
                var found = ObjectOf(thing);
                return found.GetComponentInParent<GNPC>() is { } npc && npc ? npc.gameObject : found;
            }
            public void Ignite(object thing)
            {
                if (thing is GLuaGorilla gorilla && !gorilla.IsLocal()) throw new ScriptRuntimeException("you cant set other players on fire");
                FlameManager.IgniteEntity(thing is GLuaGorilla ? GorillaTagger.Instance.gameObject : Burnable(thing), thing is GLuaPlayer || thing is GLuaGorilla);
            }
            public void Extinguish(object thing) => FlameManager.ExtinguishEntity(Burnable(thing));
            public bool IsOnFire(object thing) => FlameManager.IsEntityBurning(Burnable(thing));
            public void Dissolve(object thing, float seconds = 1f, bool electrical = false)
            {
                if (thing is GLuaPlayer || thing is GLuaGorilla) throw new ScriptRuntimeException("you cant dissolve players");
                FizzleManager.Instance?.FizzleObject(ObjectOf(thing), Mathf.Clamp(seconds, .05f, 60f), electrical);
            }

            public DynValue Shoot(ScriptExecutionContext context, Vector3 from, Vector3 way, Table options = null)
            {
                var read = new GLuaOptions(options, "gphys.Shoot", "Damage", "Range", "Spread", "Push", "Attacker", "Ignore", "Tracer");
                if (way.sqrMagnitude < 1e-8f) throw new ScriptRuntimeException("gphys.Shoot needs a direction");
                float damage = read.Number("Damage", 10f, 0f, 1e6f), spread = read.Number("Spread", 0f, 0f, 180f);
                string attacker = read.Text("Attacker") ?? "Lua";
                way = Quaternion.LookRotation(way) * Quaternion.Euler(UnityEngine.Random.insideUnitCircle * spread) * Vector3.forward;
                float range = read.Number("Range", 200f, .01f, 5000f);
                var ignore = read.Things("Ignore");
                var result = UtilLibrary.Trace(context.GetScript(), from, from + way * range, out var hit, ignore);
                var rig = PhysNetworking.FindPossessionPlayer(from, way, hit.collider ? hit.distance : range, .06f);
                if (rig && ignore.Any(o => rig.transform.IsChildOf(o.transform))) rig = null;
                Vector3 end = rig ? rig.headMesh.transform.position : hit.collider ? hit.point : from + way * 200f;
                if (read.Has("Tracer")) addon.Effects.Beam(from, end, TracerLook(context.GetScript(), read.Color("Tracer", Color.yellow)));
                if (rig)
                {
                    float distance = Vector3.Distance(from, end);
                    result.Table["Hit"] = true;
                    result.Table["HitPos"] = end;
                    result.Table["HitNormal"] = -way;
                    result.Table["Distance"] = distance;
                    result.Table["Fraction"] = Mathf.Min(1f, distance / range);
                    result.Table["Entity"] = rig.gameObject;
                    result.Table["Collider"] = DynValue.Nil;
                    result.Table["NPC"] = DynValue.Nil;
                }
                else if (hit.collider && ShootLibrary.IsRemotePlayer(hit.collider.transform)) rig = hit.collider.GetComponentInParent<VRRig>();
                if (rig)
                {
                    if (PhysNetworking.ResolvePossessionTarget(rig) is { } ridden && ridden) ridden.TakeDamage(damage, GTHealth.DamageType.Bullet, end, -way, attacker);
                    else if (GorillaTagger.Instance) PhysNetworking.DamagePlayerFromShot(null, GorillaTagger.Instance.transform, rig, damage);
                    return result;
                }
                if (!hit.collider) return result;
                if (PhysGun.IsPlayerCollider(hit.collider))
                {
                    if (ShootLibrary.IsLocalPlayer(hit.collider.transform))
                        GTHealth.Instance.Damage(damage, GTHealth.DamageType.Bullet, attacker);
                    return result;
                }
                DecalSystem.CreateBulletHole(hit, way);
                var npc = hit.collider.GetComponentInParent<GNPC>();
                if (npc) npc.TakeDamage(damage, GTHealth.DamageType.Bullet, hit.point, hit.normal, attacker);
                else if (hit.rigidbody && !hit.rigidbody.isKinematic) hit.rigidbody.AddForceAtPosition(way * read.Number("Push", 5f, 0f, 1e4f), hit.point, ForceMode.Impulse);
                return result;
            }
            static Table TracerLook(Script script, Color color)
            {
                var look = new Table(script);
                look["Color"] = color;
                look["Width"] = .015f;
                look["Seconds"] = .08f;
                return look;
            }

            public void Caption(string text, float seconds = 3f) => Caption(text, seconds, Color.white);
            public void Caption(string text, float seconds, Color color) { if (VRGUI.Instance) VRGUI.Instance.ShowCaptionsText(text ?? "", color, Mathf.Clamp(seconds, .1f, 60f), false); }
            public void Sparks(Vector3 at) { if (HL2FXLibrary.Ready) HL2FXLibrary.Instance.Sparks(at, 2, 2, Vector3.up); }
            public void PlaySound(object sound, Vector3 at, float volume = 1f)
            {
                AudioSource.PlayClipAtPoint(addon.Assets.Clip(sound), at, Mathf.Clamp01(volume));
            }
            public void Notify(string text, float seconds = 3f) =>
                NotificationSystem.Instance.ShowNotification(NotificationSystem.NotificationType.Generic, text ?? "", seconds);
            public bool InModdedLobby() => ModdingLockedMeasures.isInModdedLobby;
            public bool IsVR() => UnityEngine.XR.XRSettings.isDeviceActive;
        }

        internal sealed class InputLibrary
        {
            static UnityEngine.InputSystem.Controls.KeyControl Find(string name)
            {
                if (!Enum.TryParse<Key>(name, true, out var key) || key == Key.None) throw new ScriptRuntimeException($"no key called '{name}'");
                return Keyboard.current?[key];
            }
            public bool IsKeyDown(string name) => Find(name)?.isPressed == true;
            public bool WasKeyPressed(string name) => Find(name)?.wasPressedThisFrame == true;
            public bool WasKeyReleased(string name) => Find(name)?.wasReleasedThisFrame == true;
            static ControllerInputPoller Pads => ControllerInputPoller.instance;
            public float Trigger(bool left) => !Pads ? 0f : left ? Pads.leftControllerIndexFloat : Pads.rightControllerIndexFloat;
            public float Grip(bool left) => !Pads ? 0f : left ? Pads.leftControllerGripFloat : Pads.rightControllerGripFloat;
            public Vector2 Stick(bool left) => !Pads ? Vector2.zero : left ? Pads.leftControllerPrimary2DAxis : Pads.rightControllerPrimary2DAxis;
            static UnityEngine.InputSystem.Controls.ButtonControl Button(int which) => which switch
            {
                1 => Mouse.current?.leftButton,
                2 => Mouse.current?.rightButton,
                3 => Mouse.current?.middleButton,
                _ => throw new ScriptRuntimeException("mouse buttons are 1, 2 and 3")
            };
            public bool IsMouseDown(int which) => Button(which)?.isPressed == true;
            public bool WasMousePressed(int which) => Button(which)?.wasPressedThisFrame == true;
            public bool Primary(bool left) => Pads && (left ? Pads.leftControllerPrimaryButton : Pads.rightControllerPrimaryButton);
            public bool Secondary(bool left) => Pads && (left ? Pads.leftControllerSecondaryButton : Pads.rightControllerSecondaryButton);
        }

        internal sealed class DrawLibrary
        {
            static GUIStyle style;
            public void Text(string text, float x, float y) => Text(text, x, y, Color.white, 20);
            public void Text(string text, float x, float y, Color color, int size = 20)
            {
                if (Event.current == null) return;
                style ??= new GUIStyle { richText = false };
                style.fontSize = size;
                style.normal.textColor = color;
                GUI.Label(new Rect(x, y, Screen.width, size * 2), text ?? "", style);
            }
            public Vector2 TextSize(string text, int size = 20)
            {
                if (Event.current == null) return Vector2.zero;
                style ??= new GUIStyle { richText = false };
                style.fontSize = size;
                return style.CalcSize(new GUIContent(text ?? ""));
            }
            public void Line(float x1, float y1, float x2, float y2, Color color, float width = 2f)
            {
                if (Event.current == null) return;
                var before = GUI.matrix;
                GUIUtility.RotateAroundPivot(Mathf.Atan2(y2 - y1, x2 - x1) * Mathf.Rad2Deg, new Vector2(x1, y1));
                Box(x1, y1 - width * .5f, new Vector2(x2 - x1, y2 - y1).magnitude, width, color);
                GUI.matrix = before;
            }
            public void Texture(Texture texture, float x, float y, float width, float height) => Texture(texture, x, y, width, height, Color.white);
            public void Texture(Texture texture, float x, float y, float width, float height, Color color)
            {
                if (Event.current == null || !texture) return;
                var before = GUI.color;
                GUI.color = color;
                GUI.DrawTexture(new Rect(x, y, width, height), texture);
                GUI.color = before;
            }
            public Vector2? ToScreen(Vector3 at)
            {
                if (!Camera.main) return null;
                var spot = Camera.main.WorldToScreenPoint(at);
                return spot.z <= 0f ? null : new Vector2(spot.x, Screen.height - spot.y);
            }
            public void Box(float x, float y, float width, float height, Color color)
            {
                if (Event.current == null) return;
                var before = GUI.color;
                GUI.color = color;
                GUI.DrawTexture(new Rect(x, y, width, height), Texture2D.whiteTexture);
                GUI.color = before;
            }
        }
    }

    internal sealed class GLuaPlayer
    {
        internal static readonly GLuaPlayer Local = new GLuaPlayer();
        static GorillaTagger Tagger => GorillaTagger.Instance ? GorillaTagger.Instance : throw new ScriptRuntimeException("there is no player yet");
        static GTHealth Life => GTHealth.Instance;

        public Vector3 GetPos() => Tagger.bodyCollider.transform.position;
        public void SetPos(Vector3 at) => GTPlayer.Instance.TeleportTo(at, GTPlayer.Instance.transform.rotation, false);
        public Vector3 EyePos() => Tagger.headCollider.transform.position;
        public Vector3 GetAimVector() => (Camera.main ? Camera.main.transform : Tagger.headCollider.transform).forward;
        public Vector3 GetVelocity() => Tagger.rigidbody.linearVelocity;
        public void SetVelocity(Vector3 speed) => Life.DoLaunch(speed);
        public Transform GetHand(bool left) => left ? Tagger.leftHandTransform : Tagger.rightHandTransform;
        public float Health() => Life.currentHealth;
        public void SetHealth(float health) => Life.currentHealth = Mathf.Clamp(health, 1f, Life.maxHealth);
        public float GetMaxHealth() => Life.maxHealth;
        public void TakeDamage(float amount, string attacker = "Lua") => Life.Damage(amount, GTHealth.DamageType.Normal, attacker);
        public void Heal(float amount) => Life.Heal(Mathf.Max(0f, amount));
        public void Kill() => Life.Suicide();
        public bool IsValid() => GorillaTagger.Instance;
        public bool IsLocal() => true;
        public bool IsOnGround() => GTPlayer.Instance && (GTPlayer.Instance.BodyOnGround || GTPlayer.Instance.IsHandTouching(true) || GTPlayer.Instance.IsHandTouching(false));
        public Quaternion EyeAngles() => (Camera.main ? Camera.main.transform : Tagger.headCollider.transform).rotation;
        public VRRig GetRig() => Tagger.offlineVRRig;
        public void Vibrate(bool left, float strength = .5f, float seconds = .1f) => Tagger.StartVibration(left, Mathf.Clamp01(strength), Mathf.Clamp(seconds, 0f, 5f));
        public string Nick() => Photon.Pun.PhotonNetwork.LocalPlayer?.NickName ?? "";
        public DynValue GetEyeTrace(ScriptExecutionContext context)
        {
            Vector3 eye = Camera.main ? Camera.main.transform.position : EyePos();
            var rig = Tagger.offlineVRRig;
            return GLuaLibrary.UtilLibrary.Trace(context.GetScript(), eye, eye + GetAimVector() * 1000f, Tagger.gameObject, GTPlayer.Instance.gameObject, rig ? rig.gameObject : null);
        }
        public override string ToString() => "Player";
    }
}
