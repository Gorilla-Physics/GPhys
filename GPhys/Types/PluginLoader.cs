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

using GPhys.Abstracts;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace GPhys.Types
{
    public static class PluginLoader
    {
        private static readonly Dictionary<string, PluginLoadContext> _loadContexts = new Dictionary<string, PluginLoadContext>();
        private static readonly Dictionary<string, IGPhysPlugin> _loadedPlugins = new Dictionary<string, IGPhysPlugin>();
        private static readonly List<IGPhysPlugin> _scriptedPlugins = new List<IGPhysPlugin>();

        public static void LoadPluginsFromDirectory(string directoryPath, Plugin gphysInstance)
        {
            if (!Directory.Exists(directoryPath))
            {
                Log.Warn($"Plugin directory does not exist: {directoryPath}");
                Directory.CreateDirectory(directoryPath);
                return;
            }

            string[] pluginFiles = Directory.GetFiles(directoryPath, "*.*", SearchOption.AllDirectories);

            foreach (string file in pluginFiles)
            {
                try
                {
                    if (_loadedPlugins.ContainsKey(file))
                        continue;

                    string ext = Path.GetExtension(file).ToLowerInvariant();
                    switch (ext)
                    {
                        case ".dll":
                            if (!_loadContexts.ContainsKey(file))
                                LoadPluginFromFile(file, gphysInstance);
                            break;

                        case ".gphys":
                            LoadScriptedPlugin(file, gphysInstance);
                            break;

                        case ".lua":
                        case ".gpa":
                            if (Lua.GLua.AddonOf(file, directoryPath) is { } addon && !_loadedPlugins.ContainsKey(addon) && !Lua.GLuaAddon.IsDisabled(addon))
                                LoadLuaAddon(addon, gphysInstance);
                            break;

                        default:
                            break;
                    }
                }
                catch (Exception e)
                {
                    Log.Error($"Failed to load plugin from {file}: {e.Message}");
                }
            }
        }

        public static bool isAddonInstalled(string directoryPath, string addonName)
        {
            string[] pluginFiles = Directory.GetFiles(directoryPath, "*.*", SearchOption.AllDirectories);
            foreach (string file in pluginFiles)
            {
                string name = Path.GetFileNameWithoutExtension(file);
                if (name.Equals(addonName, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        public static bool isCleanupImplemented(string directoryPath, string addonName)
        {
            string[] pluginFiles = Directory.GetFiles(directoryPath, "*.dll", SearchOption.AllDirectories);
            foreach (string pluginFile in pluginFiles)
            {
                if (Path.GetFileNameWithoutExtension(pluginFile).Equals(addonName, StringComparison.OrdinalIgnoreCase))
                {
                    try
                    {
                        PluginLoadContext loadContext = new PluginLoadContext(pluginFile);
                        Assembly assembly = loadContext.LoadAssembly();
                        foreach (Type type in assembly.GetTypes())
                        {
                            if (typeof(IGPhysPlugin).IsAssignableFrom(type) && !type.IsInterface && !type.IsAbstract)
                            {
                                MethodInfo cleanupMethod = type.GetMethod("Cleanup");
                                if (cleanupMethod != null && cleanupMethod.GetMethodBody() != null)
                                {
                                    byte[] ilBytes = cleanupMethod.GetMethodBody().GetILAsByteArray();
                                    return ilBytes != null && ilBytes.Length > 1;
                                }
                            }
                        }
                    }
                    catch (Exception e)
                    {
                        Log.Error($"Failed to check cleanup implementation for {addonName}: {e.Message}");
                    }
                }
            }
            return false;
        }

        private static void LoadPluginFromFile(string filePath, Plugin gphysInstance)
        {
            if (_loadContexts.ContainsKey(filePath) || _loadedPlugins.ContainsKey(filePath))
            {
                Log.Warn($"Plugin already loaded: {filePath}");
                return;
            }

            var loadContext = new PluginLoadContext(filePath);
            Assembly assembly = loadContext.LoadAssembly();

            foreach (Type type in assembly.GetTypes())
            {
                if (typeof(IGPhysPlugin).IsAssignableFrom(type) && !type.IsInterface && !type.IsAbstract)
                {
                    IGPhysPlugin plugin = (IGPhysPlugin)Activator.CreateInstance(type);
                    gphysInstance.RegisterCustomPlugin(plugin);
                    _loadedPlugins[filePath] = plugin;
                    _loadContexts[filePath] = loadContext;
                    Log.Info($"Loaded plugin: {plugin.PluginName}");
                    return;
                }
                else if (type.IsClass && !type.IsAbstract && type.GetConstructor(Type.EmptyTypes) != null)
                {
                    Log.Warn($"Type {type.FullName} does not implement IGPhysPlugin interface. Skipping.");
                }
                else
                {
                    Log.Warn($"Type {type.FullName} is not a valid plugin type. It must implement IGPhysPlugin.");
                }
            }

            Log.Warn($"No valid plugin found in {filePath}");
        }

        private static void LoadScriptedPlugin(string filePath, Plugin gphysInstance)
        {
            if (_loadedPlugins.ContainsKey(filePath))
            {
                Log.Warn($"Script plugin already loaded: {filePath}");
                return;
            }

            try
            {
                string scriptSource = File.ReadAllText(filePath);
                var lexer = new GPLang.Lexer(scriptSource);
                var tokens = lexer.Tokenize();

                var parser = new GPLang.Parser(tokens);
                var ast = parser.ParsePlugin();

                var plugin = new GPLang.GPhysAddonInterpreter(ast);

                gphysInstance.RegisterCustomPlugin(plugin);

                _loadedPlugins[filePath] = plugin;
                _scriptedPlugins.Add(plugin);

                Log.Info($"Loaded scripted plugin: {plugin.PluginName}");
            }
            catch (Exception ex)
            {
                Log.Error($"Error loading scripted plugin: {filePath}\n{ex}");
            }
        }

        private static void LoadLuaAddon(string filePath, Plugin gphysInstance)
        {
            var addon = new Lua.GLuaAddon(filePath);
            _loadedPlugins[filePath] = addon;
            gphysInstance.RegisterCustomPlugin(addon);
        }

        internal static bool IsLoaded(string filePath) => _loadedPlugins.ContainsKey(filePath);

        /// <summary>Picks up new addons and lets go of lua ones whose file is gone.</summary>
        public static void Refresh(Plugin gphysInstance)
        {
            foreach (string gone in _loadedPlugins.Where(p => p.Value is Lua.GLuaAddon && !Lua.GLua.IsAddon(p.Key)).Select(p => p.Key).ToArray())
                UnloadPlugin(gone, gphysInstance);
            LoadPluginsFromDirectory(AddonFolder, gphysInstance);
            SpawnMenu.RefreshLuaAddons();
        }

        internal static string AddonFolder => Path.Combine(BepInEx.Paths.PluginPath, "GPhysPlugins");

        internal static void SetLuaAddonEnabled(string filePath, bool on, Plugin gphysInstance)
        {
            Lua.GLuaAddon.SetDisabled(filePath, !on);
            if (on && !IsLoaded(filePath)) LoadLuaAddon(filePath, gphysInstance);
            else if (!on && IsLoaded(filePath)) UnloadPlugin(filePath, gphysInstance);
            SpawnMenu.RefreshLuaAddons();
        }

        public static void UpdateScriptedPlugins() => _scriptedPlugins.ForEach(plugin => { try { plugin.Update(); } catch (Exception e) { Log.Exception(e); } });

        public static void UnloadPlugin(string filePath, Plugin gphysInstance)
        {
            if (!_loadedPlugins.TryGetValue(filePath, out var plugin))
            {
                Log.Warn($"Plugin not loaded or already unloaded: {filePath}");
                return;
            }

            gphysInstance.UnregisterCustomPlugin(plugin);
            _loadedPlugins.Remove(filePath);

            if (_loadContexts.ContainsKey(filePath))
                _loadContexts.Remove(filePath);

            if (_scriptedPlugins.Contains(plugin))
                _scriptedPlugins.Remove(plugin);

            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();

            Log.Info($"Unloaded plugin from: {filePath}");
        }

        private class PluginLoadContext
        {
            private readonly string _pluginPath;
            private Assembly _assembly;

            public PluginLoadContext(string pluginPath)
            {
                _pluginPath = pluginPath;
            }

            public Assembly LoadAssembly()
            {
                if (_assembly == null)
                {
                    _assembly = Assembly.LoadFrom(_pluginPath);
                }
                return _assembly;
            }
        }
    }
}
