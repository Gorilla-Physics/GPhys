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
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using ExitGames.Client.Photon.StructWrapping;
using GPhys.Abstracts;
using GPhys.Types.Objects;
using MoonSharp.Interpreter;
using UnityEngine.InputSystem;
using static GPhys.Plugin;

namespace GPhys.Types
{
    public class GLua : Singleton<GLua>
    {
        public class GLua_Script
        {
            public string name;
            public string code;
            public bool loaded = false;
            public bool didFail = false;
            public Table env; 

            public object[] cache;

            public GLua_Script(string name, string code)
            {
                this.name = name;
                this.code = code;
            }
        }

        private Script _script;
        private Dictionary<string, DynValue> _loadedScripts;
        private Dictionary<string, Table> _namespaceTables;
        private HashSet<string> _registeredTypes;
        private HashSet<string> _loadedAssemblies;

        public List<GLua_Script> scriptsToLoad = new List<GLua_Script>();
        public List<GLua_Script> loadedScripts = new List<GLua_Script>();

        public void Init()
        {
            _script = new Script();
            _loadedScripts = new Dictionary<string, DynValue>(StringComparer.Ordinal);
            _namespaceTables = new Dictionary<string, Table>(StringComparer.Ordinal);
            _registeredTypes = new HashSet<string>(StringComparer.Ordinal);
            _loadedAssemblies = new HashSet<string>(StringComparer.Ordinal);

            PlanLoadScriptsFromDirectory(Path.Combine(Paths.PluginPath, "GPhysPlugins"));
            RegisterAllReferencedAssemblies();

            _script.Globals["print"] = (Action<string>)Console.WriteLine;


        }

        public void PlanLoadScriptsFromDirectory(string directory)
        {
            var files = System.IO.Directory.GetFiles(directory, "*.lua", System.IO.SearchOption.AllDirectories);
            for(int i = 0; i < files.Length; i++)
            {
                var path = files[i];
                try
                {
                    var code = System.IO.File.ReadAllText(path);
                    var name = System.IO.Path.GetFileNameWithoutExtension(path);
                    PlanLoadScript(name, code);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[GLua] Error planning script from file '{path}': {ex.Message}");
                }
            }
        }

        public void PlanLoadScript(string name, string code)
        {
            try
            {
                scriptsToLoad.Add(new GLua_Script(name, code));
                // we load the scripts once the script is finished.
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[GLua] Error planning script '{name}': {ex.Message}");
            }
        }
        public void LoadScript(GLua_Script script)
        {
            try
            {
                script.env = new Table(_script);
                Table envMeta = new Table(_script);
                envMeta["__index"] = _script.Globals;
                script.env.MetaTable = envMeta;

                BindImportFunctions(script.env, new HashSet<string>(StringComparer.OrdinalIgnoreCase));

                DynValue chunk = _script.LoadString(script.code, script.env, script.name);
                _loadedScripts[script.name] = chunk;
                script.loaded = true;
                loadedScripts.Add(script);

                _script.Call(chunk);

                DynValue updateFn = script.env.Get("Update");
                script.cache = new object[] { updateFn };
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[GLua] Error loading script '{script.name}': {ex.Message}");
            }
            
        }

        public void Update()
        {
            for (int i = 0; i < loadedScripts.Count; i++)
            {
                var script = loadedScripts[i];
                if (!script.loaded || script.didFail) continue;
                if (script.cache == null || script.cache[0] == null) continue;

                var updateFn = script.cache[0] as DynValue;
                if (updateFn == null || updateFn.IsNil() || updateFn.Type != DataType.Function)
                    continue;

                _script.Call(updateFn);
            }
        }

        private void RegisterAllReferencedAssemblies()
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var currentAssembly = Assembly.GetExecutingAssembly();
            var assemblyNames = currentAssembly.GetReferencedAssemblies();

            var allTypesToRegister = new List<Type>(1000);

            foreach (var asmName in assemblyNames)
            {
                if (_loadedAssemblies.Contains(asmName.FullName))
                    continue;

                try
                {
                    var assembly = Assembly.Load(asmName);
                    if (assembly == null) continue;

                    _loadedAssemblies.Add(asmName.FullName);

                    var types = assembly.GetTypes().Where(IsValidLuaType).ToList();
                    allTypesToRegister.AddRange(types);
                }
                catch (Exception ex)
                {
                }
            }

            try
            {
                var types = currentAssembly.GetTypes().Where(IsValidLuaType).ToList();
                allTypesToRegister.AddRange(types);
                _loadedAssemblies.Add(currentAssembly.FullName);
            }
            catch { }

            allTypesToRegister = allTypesToRegister
                .GroupBy(t => t.FullName)
                .Select(g => g.First())
                .ToList();

            RegisterTypesOptimized(allTypesToRegister);

            sw.Stop();
            Console.WriteLine($"[GLua] Registered {_registeredTypes.Count} types from {_loadedAssemblies.Count} assemblies in {sw.ElapsedMilliseconds}ms");
        }

        private static bool IsValidLuaType(Type type)
        {
            return type != null
                && type.IsPublic
                && !type.Namespace.StartsWith("<")  
                && !type.Namespace.StartsWith("System.Private")  
                && type.Name[0] != '<'   
                && !type.IsGenericTypeDefinition     
                && type != typeof(void);
        }
        public string currentScript;
        public bool showExecutor = true;

        public void OnGUI()
        {
            if(Keyboard.current.homeKey.wasPressedThisFrame)
            {
                showExecutor = !showExecutor;
            }
            if (!showExecutor) return;
            // executor
            currentScript = UnityEngine.GUI.TextArea(new UnityEngine.Rect(10, 10, 400, 200), currentScript);
            if (UnityEngine.GUI.Button(new UnityEngine.Rect(10, 220, 100, 30), "Execute"))
            {
                ExecuteString(currentScript);
            }
        }

        private void RegisterTypesOptimized(List<Type> types)
        {
            var typesByNamespace = types
                .GroupBy(t => t.Namespace ?? "")
                .OrderBy(g => g.Key.Count(c => c == '.'))
                .ToList();

            foreach (var nsGroup in typesByNamespace)
            {
                var namespaceKey = nsGroup.Key;
                Table nsTable = GetOrCreateNamespaceTable(namespaceKey);
                foreach (var type in nsGroup)
                {
                    if (_registeredTypes.Contains(type.FullName))
                        continue;

                    try
                    {
                        UserData.RegisterType(type);

                        // Create constructor delegate
                        var callback = new Func<ScriptExecutionContext, CallbackArguments, DynValue>((context, args) =>
                        {
                            try
                            {
                                var dynArgs = args.GetArray();

                                if (dynArgs.Length == 0)
                                {
                                    return DynValue.FromObject(_script, Activator.CreateInstance(type));
                                }

                                var ctor = type.GetConstructors()
                                    .Where(c => c.GetParameters().Length == dynArgs.Length)
                                    .FirstOrDefault();

                                if (ctor == null)
                                    return DynValue.NewString($"No constructor found for {type.Name} with {dynArgs.Length} args");

                                var parameters = ctor.GetParameters();
                                var converted = new object[dynArgs.Length];

                                for (int i = 0; i < dynArgs.Length; i++)
                                {
                                    var raw = dynArgs[i].ToObject();
                                    var targetType = parameters[i].ParameterType;

                                    try
                                    {
                                        if (targetType.IsGenericType && targetType.GetGenericTypeDefinition() == typeof(Nullable<>))
                                            targetType = Nullable.GetUnderlyingType(targetType);

                                        if (raw == null || targetType.IsInstanceOfType(raw))
                                            converted[i] = raw;
                                        else
                                            converted[i] = Convert.ChangeType(raw, targetType);
                                    }
                                    catch
                                    {
                                        converted[i] = raw;
                                    }
                                }

                                return DynValue.FromObject(_script, ctor.Invoke(converted));
                            }
                            catch (Exception ex)
                            {
                                Console.WriteLine($"[GLua] Constructor error for {type.Name}: {ex.InnerException?.Message ?? ex.Message}");
                                return DynValue.Nil;
                            }
                        });
                        nsTable[type.Name] = CreateTypeProxy(type);
                        _registeredTypes.Add(type.FullName);
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"[GLua] Error registering type '{type.FullName}': {ex.Message}");
                    }
                }
            }
            WhenEverythingHasLoaded();
        }

        public void WhenEverythingHasLoaded()
        {
            foreach (var script in scriptsToLoad)
            {
                LoadScript(script);
            }
            scriptsToLoad.Clear();
        }

        private Table GetOrCreateNamespaceTable(string fullNamespace)
        {
            if (_namespaceTables.TryGetValue(fullNamespace, out var cached))
                return cached;

            var parts = fullNamespace.Split('.');
            Table currentTable = _script.Globals;

            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < parts.Length; i++)
            {
                var part = parts[i];
                sb.Append(part);
                var partialPath = sb.ToString();

                var existing = currentTable.Get(part);
                if (existing.IsNil())
                {
                    var newTable = new Table(_script);
                    currentTable.Set(part, DynValue.NewTable(newTable)); 
                    _namespaceTables[partialPath] = newTable;
                    currentTable = newTable;
                }
                else
                {
                    currentTable = existing.Table;
                    if (!_namespaceTables.ContainsKey(partialPath))
                        _namespaceTables[partialPath] = currentTable;
                }

                sb.Append('.');
            }

            _namespaceTables[fullNamespace] = currentTable;
            return currentTable;
        }

        public void LoadScript(string scriptName, string scriptCode)
        {
            try
            {
                DynValue chunk = _script.LoadString(scriptCode, null, scriptName);
                _loadedScripts[scriptName] = chunk;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[GLua] Error loading script '{scriptName}': {ex.Message}");
            }
        }

        public DynValue RunScript(string scriptName)
        {
            if (_loadedScripts.TryGetValue(scriptName, out DynValue chunk))
            {
                try
                {
                    return _script.Call(chunk);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[GLua] Error running script '{scriptName}': {ex.Message}");
                    return DynValue.Nil;
                }
            }

            Console.WriteLine($"[GLua] Script '{scriptName}' not loaded.");
            return DynValue.Nil;
        }

        public DynValue ExecuteString(string scriptCode)
        {
            try
            {
                return _script.DoString(scriptCode);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[GLua] Error executing script: {ex.Message}");
                return DynValue.Nil;
            }
        }

        public void SetGlobal(string name, object value)
        {
            _script.Globals[name] = value;
        }

        public DynValue GetGlobal(string name)
        {
            return _script.Globals.Get(name);
        }

        private Table CreateTypeProxy(Type type)
        {
            var typeTable = new Table(_script);
            var metaTable = new Table(_script);

            metaTable["__call"] = (Func<DynValue[], DynValue>)((args) =>
            {
                try
                {
                    if (args.Length == 0)
                        return DynValue.FromObject(_script, Activator.CreateInstance(type));

                    var ctor = type.GetConstructors()
                        .Where(c => c.GetParameters().Length == args.Length)
                        .FirstOrDefault();

                    if (ctor == null) return DynValue.Nil;

                    var parameters = ctor.GetParameters();
                    var converted = new object[args.Length];

                    for (int i = 0; i < args.Length; i++)
                    {
                        var raw = args[i].ToObject();
                        var targetType = parameters[i].ParameterType;

                        if (targetType.IsGenericType && targetType.GetGenericTypeDefinition() == typeof(Nullable<>))
                            targetType = Nullable.GetUnderlyingType(targetType);

                        if (raw == null || targetType.IsInstanceOfType(raw))
                            converted[i] = raw;
                        else
                            converted[i] = Convert.ChangeType(raw, targetType);
                    }

                    return DynValue.FromObject(_script, ctor.Invoke(converted));
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[GLua] Constructor error for {type.Name}: {ex.InnerException?.Message ?? ex.Message}");
                    return DynValue.Nil;
                }
            });

            metaTable["__index"] = (Func<Table, DynValue, DynValue>)((tbl, key) =>
            {
                if (key.Type != DataType.String) return DynValue.Nil;
                var memberName = key.String;

                var bindingFlags = BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy;

                var prop = type.GetProperty(memberName, bindingFlags);
                if (prop != null)
                {
                    try { return DynValue.FromObject(_script, prop.GetValue(null)); }
                    catch { return DynValue.Nil; }
                }

                var field = type.GetField(memberName, bindingFlags);
                if (field != null)
                {
                    try { return DynValue.FromObject(_script, field.GetValue(null)); }
                    catch { return DynValue.Nil; }
                }

                var methods = type.GetMethods(bindingFlags)
                    .Where(m => m.Name == memberName)
                    .ToArray();

                if (methods.Length > 0)
                {
                    return DynValue.NewCallback((ctx, methodArgs) =>
                    {
                        var method = methods.FirstOrDefault(m => m.GetParameters().Length == methodArgs.Count);
                        if (method == null) return DynValue.Nil;

                        var parameters = method.GetParameters();
                        var converted = new object[methodArgs.Count];
                        for (int i = 0; i < methodArgs.Count; i++)
                        {
                            var raw = methodArgs[i].ToObject();
                            var targetType = parameters[i].ParameterType;
                            converted[i] = raw == null || targetType.IsInstanceOfType(raw)
                                ? raw
                                : Convert.ChangeType(raw, targetType);
                        }

                        return DynValue.FromObject(_script, method.Invoke(null, converted));
                    });
                }

                return DynValue.Nil;
            });

            typeTable.MetaTable = metaTable;
            return typeTable;
        }

        public void PrintRegistrationStats()
        {
            Console.WriteLine("[GLua] Registration Statistics:");
            Console.WriteLine($"  Total Types Registered: {_registeredTypes.Count}");
            Console.WriteLine($"  Total Assemblies Loaded: {_loadedAssemblies.Count}");
            Console.WriteLine($"  Total Namespaces: {_namespaceTables.Count}");

            var namespaceCounts = _registeredTypes
                .GroupBy(t => t.Substring(0, t.LastIndexOf('.')))
                .OrderByDescending(g => g.Count())
                .Take(10);

            Console.WriteLine("\n  Top 10 Namespaces by Type Count:");
            foreach (var nsGroup in namespaceCounts)
            {
                Console.WriteLine($"    {nsGroup.Key}: {nsGroup.Count()} types");
            }
        }
        private void BindImportFunctions(Table env, HashSet<string> visited)
        {
            env["ReferenceNamespace"] = (Action<string>)(ns => ReferenceNamespaceInto(env, ns));
            env["ReferenceLua"] = (Action<string>)(path => ReferenceLuaInto(env, path, visited));
        }
        private void ReferenceNamespaceInto(Table targetEnv, string ns)
        {
            ns ??= "";

            if (!_namespaceTables.TryGetValue(ns, out var nsTable))
            {
                Console.WriteLine($"[GLua] ReferenceNamespace: namespace '{ns}' not found or not yet registered.");
                return;
            }

            foreach (var pair in nsTable.Pairs)
            {
                targetEnv.Set(pair.Key, pair.Value);
            }
        }

        private void ReferenceLuaInto(Table targetEnv, string path, HashSet<string> visited)
        {
            visited ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (!visited.Add(path))
            {
                Console.WriteLine($"[GLua] ReferenceLua: circular or duplicate reference to '{path}', skipping.");
                return;
            }

            string basePath = Path.Combine(Paths.PluginPath, "GPhysPlugins");
            string candidate = path.EndsWith(".lua", StringComparison.OrdinalIgnoreCase) ? path : path + ".lua";
            string fullPath = Path.Combine(basePath, candidate);

            if (!File.Exists(fullPath))
            {
                Console.WriteLine($"[GLua] ReferenceLua: file '{fullPath}' not found.");
                return;
            }

            string code;
            try
            {
                code = File.ReadAllText(fullPath);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[GLua] ReferenceLua: failed to read '{fullPath}': {ex.Message}");
                return;
            }

            var refEnv = new Table(_script);
            var refMeta = new Table(_script);
            refMeta["__index"] = _script.Globals;
            refEnv.MetaTable = refMeta;

            // referenced scripts can themselves call ReferenceNamespace/ReferenceLua
            BindImportFunctions(refEnv, visited);

            try
            {
                DynValue chunk = _script.LoadString(code, refEnv, Path.GetFileNameWithoutExtension(fullPath));
                _script.Call(chunk);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[GLua] ReferenceLua: error executing '{fullPath}': {ex.Message}");
                return;
            }

            // pull everything the referenced script defined (functions, namespace refs, locals set as globals)
            // into the calling script's environment
            foreach (var pair in refEnv.Pairs)
            {
                targetEnv.Set(pair.Key, pair.Value);
            }
        }
    }
}