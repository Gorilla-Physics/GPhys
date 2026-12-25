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
using GPhys.Types.Objects;
using MoonSharp.Interpreter;
using MoonSharp.Interpreter.Interop;
using MoonSharp.Interpreter.Interop.BasicDescriptors;
using MoonSharp.Interpreter.Interop.RegistrationPolicies;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using UnityEngine;

namespace GPhys.Types.Lua
{
    internal static class GLuaTypes
    {
        static readonly HashSet<string> EngineNamespaces = new HashSet<string>
        {
            "UnityEngine", "UnityEngine.AI", "UnityEngine.Animations", "UnityEngine.Audio", "UnityEngine.Events", "UnityEngine.Rendering",
            "UnityEngine.UI", "UnityEngine.InputSystem", "UnityEngine.InputSystem.Controls", "TMPro"
        };

        static readonly HashSet<string> Blocked = new HashSet<string>
        {
            "Application", "AssetBundle", "AssetBundleCreateRequest", "AssetBundleRequest", "AssetBundleManifest", "WWW", "WWWForm", "PlayerPrefs",
            "SystemInfo", "Microphone", "WebCamTexture", "WebCamDevice", "ScreenCapture", "GUIUtility", "TextEditor", "Caching", "Cache", "Handheld",
            "Ping", "Social", "RemoteSettings", "LocationService", "Security", "Types", "ResourcesAPI", "AnimationEvent", "UnityEventTools",
            "AndroidJNI", "AndroidJNIHelper", "AndroidJavaObject", "AndroidJavaClass", "AndroidJavaProxy", "AndroidJavaException", "StackTraceUtility"
        };

        static readonly HashSet<string> HiddenMembers = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "SendMessage", "SendMessageUpwards", "BroadcastMessage", "Invoke", "InvokeRepeating", "StartCoroutine", "StartCoroutineAuto", "GetType"
        };

        internal static bool IsHidden(string member) => member != null && HiddenMembers.Contains(member.IndexOf('_') < 0 ? member : member.Replace("_", ""));

        static readonly HashSet<string> GPhysTypes = new HashSet<string>
        {
            "GTHealth", "HEVSuit", "HL2FXLibrary", "HL2Props", "GSounds", "Beam"
        };

        static readonly HashSet<string> GorillaTypes = new HashSet<string>
        {
            "GorillaLocomotion.GTPlayer", "GorillaTagger", "VRRig", "ControllerInputPoller"
        };

        static readonly string[] DefaultNamespaces = { "UnityEngine", "GPhys.Abstracts", "GPhys.Types.Objects", "GPhys.Types", "GorillaLocomotion", "" };

        static readonly HashSet<Type> own = new HashSet<Type>();
        static readonly Dictionary<Type, bool> verdicts = new Dictionary<Type, bool>();
        static Dictionary<string, Type> index;
        static HashSet<string> namespaces;
        static bool ready;

        static Dictionary<string, Type> everything;
        static HashSet<string> everyNamespace;
        static int assembliesSeen;
        internal static bool Opened;

        static readonly Type[] Bases = { typeof(UnityEngine.Object), typeof(Component), typeof(Behaviour), typeof(MonoBehaviour), typeof(GameObject), typeof(GNPC) };

        sealed class Policy : DefaultRegistrationPolicy, IRegistrationPolicy
        {
            public override bool AllowTypeAutoRegistration(Type type) => IsAllowed(type) || (Opened && Describable(type));
        }

        internal static void Setup()
        {
            if (ready) return;
            ready = true;
            UserData.RegistrationPolicy = new Policy();
            foreach (var type in new[]
            {
                typeof(GLuaType), typeof(GLuaNamespace), typeof(GConsole.ConVar), typeof(GLuaPlayer), typeof(GLuaLibrary.HookLibrary),
                typeof(GLuaLibrary.TimerLibrary), typeof(GLuaLibrary.CommandLibrary), typeof(GLuaLibrary.FileLibrary), typeof(GLuaLibrary.UtilLibrary),
                typeof(GLuaLibrary.EntityLibrary), typeof(GLuaLibrary.ScriptedEntityLibrary), typeof(GLuaLibrary.GPhysLibrary),
                typeof(GLuaLibrary.InputLibrary), typeof(GLuaLibrary.DrawLibrary), typeof(GLuaAssets), typeof(GLuaEffects), typeof(GLuaEffect),
                typeof(GLuaSounds), typeof(GLuaGorilla)
            })
            {
                own.Add(type);
                UserData.RegisterType(type);
            }
            foreach (var type in Bases) UserData.RegisterType(type);

            var options = Script.GlobalOptions;
            options.CustomConverters.SetScriptToClrCustomConversion(DataType.UserData, typeof(Type), v => (v.UserData.Object as GLuaType)?.Type ?? v.UserData.Object as Type);
            options.CallbackInvoker = (function, args) => Call(function, args) ?? DynValue.Nil;
            options.DelegateFactory = MakeDelegate;
            options.MemberGate = Gate;
            options.DescriptorFilter = Filter;
            options.OnUnconvertible = (script, thing) => { if (Nearest(thing.GetType()) is { } type) Demand(script, type); };
        }

        static bool Describable(Type type) => type.IsVisible && !type.IsArray && !type.IsPointer && !type.IsByRef && !type.IsByRefLike && !type.ContainsGenericParameters &&
            !typeof(Delegate).IsAssignableFrom(type) && !typeof(System.Collections.IList).IsAssignableFrom(type) && !typeof(System.Collections.IDictionary).IsAssignableFrom(type);

        static Type Nearest(Type type)
        {
            while (type != null && !Describable(type)) type = type.BaseType;
            return type == typeof(object) || type == typeof(ValueType) || type == typeof(Array) ? null : type;
        }

        static void Gate(Script script, Type type, string member)
        {
            if (own.Contains(type)) return;
            if (!IsAllowed(type) && !IsBase(type) || IsHidden(member)) Demand(script, type, member);
        }

        static bool IsBase(Type type) => Array.IndexOf(Bases, type) >= 0;

        internal static bool CanUse(Script script, Type type) => IsAllowed(type) || IsBase(type) || GLuaAddon.Of(script)?.FullAccess == true;

        internal static void Demand(Script script, Type type, string member = null)
        {
            if (!IsHidden(member) && (IsAllowed(type) || IsBase(type))) return;
            var addon = GLuaAddon.Of(script);
            if (addon == null) throw new ScriptRuntimeException($"lua isnt allowed near {type.Name}");
            if (addon.FullAccess) return;
            var use = GLuaAccess.Use(type, member, "found while it was running");
            addon.Refuse(use);
            throw new ScriptRuntimeException($"{use.What} needs the player's OK first");
        }

        static IUserDataDescriptor Filter(Script script, object thing, IUserDataDescriptor found)
        {
            if (found == null && GLuaAddon.Of(script)?.FullAccess == true && !(thing is System.Collections.IEnumerable) && Nearest(thing.GetType()) is { } near)
                return UserData.GetDescriptorForType(near, false);
            if (found == null || own.Contains(found.Type) || CanUse(script, found.Type)) return found;
            for (var up = thing.GetType(); up != null; up = up.BaseType)
                if (IsAllowed(up) || IsBase(up)) return UserData.GetDescriptorForType(up, false);
            return null;
        }

        internal static bool IsAllowed(Type type)
        {
            if (type == null) return false;
            lock (verdicts)
            {
                if (!verdicts.TryGetValue(type, out bool allowed)) verdicts[type] = allowed = Judge(type);
                return allowed;
            }
        }

        static bool Judge(Type type)
        {
            if (own.Contains(type)) return true;
            if (type.IsArray || type.IsPointer || type.IsByRef || type.IsGenericType || type.IsByRefLike || typeof(Delegate).IsAssignableFrom(type)) return false;
            if (type.IsNested) return type.IsNestedPublic && !Blocked.Contains(type.Name) && IsAllowed(type.DeclaringType);
            if (typeof(Attribute).IsAssignableFrom(type)) return false;
            string space = type.Namespace ?? "", assembly = type.Assembly.GetName().Name;
            if (type.Assembly == typeof(GLua).Assembly && (space.StartsWith("GPhys") || GorillaTypes.Contains(type.FullName)))
                return space == "GPhys.Abstracts" || space == "GPhys.Types.Objects" || (space == "GPhys.Types" && GPhysTypes.Contains(type.Name)) || GorillaTypes.Contains(type.FullName);
            if (GorillaTypes.Contains(type.FullName)) return true;
            return type.IsPublic && EngineNamespaces.Contains(space) && !Blocked.Contains(type.Name) &&
                (assembly.StartsWith("UnityEngine") || assembly == "Unity.InputSystem" || assembly == "Unity.TextMeshPro");
        }

        static void BuildIndex()
        {
            if (index != null) return;
            index = new Dictionary<string, Type>(StringComparer.Ordinal);
            namespaces = new HashSet<string>(StringComparer.Ordinal);
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                string name = assembly.GetName().Name;
                if (name == "Assembly-CSharp" && assembly != typeof(GLua).Assembly)
                {
                    foreach (string wanted in GorillaTypes) Add(assembly.GetType(wanted, false));
                    continue;
                }
                if (assembly != typeof(GLua).Assembly && !name.StartsWith("UnityEngine") && name != "Unity.InputSystem" && name != "Unity.TextMeshPro") continue;
                Type[] types;
                try { types = assembly.GetTypes(); }
                catch (ReflectionTypeLoadException e) { types = e.Types; }
                foreach (var type in types) Add(type);
            }
            void Add(Type type)
            {
                if (type == null || type.IsNested || !IsAllowed(type)) return;
                index[type.FullName] = type;
                for (string at = type.Namespace; !string.IsNullOrEmpty(at); at = at.Contains('.') ? at.Substring(0, at.LastIndexOf('.')) : null) namespaces.Add(at);
            }
        }

        internal static IEnumerable<Type> AllowedTypes()
        {
            BuildIndex();
            return index.Values;
        }

        static void BuildEverything()
        {
            var loaded = AppDomain.CurrentDomain.GetAssemblies();
            if (everything != null && loaded.Length == assembliesSeen) return;
            assembliesSeen = loaded.Length;
            everything = new Dictionary<string, Type>(StringComparer.Ordinal);
            everyNamespace = new HashSet<string>(StringComparer.Ordinal);
            foreach (var assembly in loaded)
            {
                if (assembly.IsDynamic) continue;
                Type[] types;
                try { types = assembly.GetTypes(); }
                catch (ReflectionTypeLoadException e) { types = e.Types; }
                catch (Exception e)
                {
                    Log.Chatty($"lua couldnt look inside {assembly.GetName().Name}: {e.Message}");
                    continue;
                }
                foreach (var type in types)
                {
                    if (type == null || !type.IsPublic || type.IsGenericTypeDefinition || everything.ContainsKey(type.FullName)) continue;
                    everything[type.FullName] = type;
                    for (string at = type.Namespace; !string.IsNullOrEmpty(at) && everyNamespace.Add(at); at = at.Contains('.') ? at.Substring(0, at.LastIndexOf('.')) : null) { }
                }
            }
        }

        static Type Lookup(string full)
        {
            BuildIndex();
            if (index.TryGetValue(full, out var type)) return type;
            BuildEverything();
            return everything.TryGetValue(full, out type) ? type : null;
        }

        static Type LookupShort(string name, IEnumerable<string> extra)
        {
            Type risky = null;
            foreach (string space in extra.Concat(DefaultNamespaces))
            {
                var type = Lookup(space.Length == 0 ? name : space + "." + name);
                if (type != null && IsAllowed(type)) return type;
                risky ??= type;
            }
            return risky;
        }

        internal static Type Resolve(List<string> parts, IEnumerable<string> spaces, out int used)
        {
            used = 1;
            var type = LookupShort(parts[0], spaces);
            string path = parts[0];
            while (type == null && used < parts.Count && NamespaceExists(path))
            {
                path += "." + parts[used++];
                type = Lookup(path);
            }
            while (type != null && used < parts.Count && type.GetNestedType(parts[used]) is { } nested)
            {
                type = nested;
                used++;
            }
            return type;
        }

        internal static DynValue Find(GLuaAddon addon, string name)
        {
            var type = LookupShort(name, addon.Namespaces);
            if (type != null && !IsAllowed(type))
            {
                if (addon.Names.Contains(name)) return DynValue.Nil;
                Demand(addon.Script, type);
            }
            if (type != null) return DynValue.FromObject(addon.Script, new GLuaType(type));
            return !addon.Names.Contains(name) && NamespaceExists(name) ? DynValue.FromObject(addon.Script, new GLuaNamespace(name)) : DynValue.Nil;
        }

        internal static DynValue FindIn(Script script, string space, string name)
        {
            string full = space + "." + name;
            if (Lookup(full) is { } type)
            {
                Demand(script, type);
                return DynValue.FromObject(script, new GLuaType(type));
            }
            if (NamespaceExists(full)) return DynValue.FromObject(script, new GLuaNamespace(full));
            throw new ScriptRuntimeException($"{full} doesnt exist");
        }

        internal static bool NamespaceExists(string space)
        {
            BuildIndex();
            if (namespaces.Contains(space)) return true;
            BuildEverything();
            return everyNamespace.Contains(space);
        }

        internal static DynValue Wrap(Script script, object value)
        {
            if (value is UnityEngine.Object unity && !unity) return DynValue.Nil;
            return DynValue.FromObject(script, value);
        }

        static DynValue Call(Closure function, object[] args)
        {
            var addon = GLuaAddon.Of(function.OwnerScript);
            if (addon == null || !GLua.Allowed) return null;
            return addon.Invoke(DynValue.NewClosure(function), "callback", args.Select(addon.ToLua).ToArray());
        }

        static Delegate MakeDelegate(Closure function, Type type)
        {
            var signature = type.GetMethod("Invoke");
            var parameters = signature.GetParameters().Select(p => Expression.Parameter(p.ParameterType, p.Name)).ToArray();
            if (parameters.Any(p => p.IsByRef || p.Type.IsByRefLike)) throw new ScriptRuntimeException($"cant turn a lua function into {type.Name}");
            var args = Expression.NewArrayInit(typeof(object), parameters.Select(p => Expression.Convert(p, typeof(object))));
            Func<object[], object> run = values =>
            {
                var result = Call(function, values);
                if (signature.ReturnType == typeof(void)) return null;
                try { if (result != null && !result.IsNil()) return result.ToObject(signature.ReturnType); }
                catch (ScriptRuntimeException e) { GLua.Print($"[Lua] {e.Message}", GConsole.LogLevel.Error); }
                return signature.ReturnType.IsValueType ? Activator.CreateInstance(signature.ReturnType) : null;
            };
            Expression body = Expression.Invoke(Expression.Constant(run), args);
            return Expression.Lambda(type, signature.ReturnType == typeof(void) ? body : Expression.Convert(body, signature.ReturnType), parameters).Compile();
        }
    }

    internal sealed class GLuaType : IUserDataType
    {
        internal readonly Type Type;
        readonly UserData statics;

        internal GLuaType(Type type)
        {
            Type = type;
            statics = UserData.CreateStatic(type)?.UserData ?? throw new ScriptRuntimeException($"lua isnt allowed near {type.Name}");
        }

        public DynValue Index(Script script, DynValue index, bool isDirectIndexing)
        {
            var value = statics.Descriptor.Index(script, null, index, isDirectIndexing);
            for (var up = Type.BaseType; value == null && up != null; up = up.BaseType)
                if (GLuaTypes.CanUse(script, up) && UserData.CreateStatic(up)?.UserData.Descriptor is { } parent) value = parent.Index(script, null, index, isDirectIndexing);
            if (value == null) throw new ScriptRuntimeException($"{Type.Name} has nothing called {index.ToPrintString()}");
            if (value.Type != DataType.UserData || value.UserData.Object != null) return value;
            GLuaTypes.Demand(script, value.UserData.Descriptor.Type);
            return DynValue.FromObject(script, new GLuaType(value.UserData.Descriptor.Type));
        }

        public bool SetIndex(Script script, DynValue index, DynValue value, bool isDirectIndexing) =>
            statics.Descriptor.SetIndex(script, null, index, value, isDirectIndexing);

        public DynValue MetaIndex(Script script, string metaname)
        {
            if (metaname == "__call")
                return DynValue.NewCallback((context, args) =>
                {
                    if (typeof(Component).IsAssignableFrom(Type)) throw new ScriptRuntimeException($"{Type.Name} goes on a GameObject, use go:AddComponent({Type.Name})");
                    var make = statics.Descriptor.Index(script, null, DynValue.NewString("__new"), true);
                    if (make == null) throw new ScriptRuntimeException($"you cant make a {Type.Name}");
                    return make.Callback.Invoke(context, args.GetArray(1));
                });
            if (metaname == "__eq")
                return DynValue.NewCallback((_, args) => DynValue.NewBoolean((args[0].UserData?.Object as GLuaType)?.Type == (args[1].UserData?.Object as GLuaType)?.Type));
            return null;
        }

        public override string ToString() => Type.FullName;
    }

    internal sealed class GLuaNamespace : IUserDataType
    {
        readonly string name;
        internal GLuaNamespace(string name) => this.name = name;
        public DynValue Index(Script script, DynValue index, bool isDirectIndexing) => GLuaTypes.FindIn(script, name, index.CastToString());
        public bool SetIndex(Script script, DynValue index, DynValue value, bool isDirectIndexing) => false;
        public DynValue MetaIndex(Script script, string metaname) => null;
        public override string ToString() => name;
    }
}
