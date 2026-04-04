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
                Debug.LogWarning($"Plugin directory does not exist: {directoryPath}");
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

                        default:
                            break;
                    }
                }
                catch (Exception e)
                {
                    Debug.LogError($"Failed to load plugin from {file}: {e.Message}");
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
                        Debug.LogError($"Failed to check cleanup implementation for {addonName}: {e.Message}");
                    }
                }
            }
            return false;
        }

        private static void LoadPluginFromFile(string filePath, Plugin gphysInstance)
        {
            if (_loadContexts.ContainsKey(filePath) || _loadedPlugins.ContainsKey(filePath))
            {
                Debug.LogWarning($"Plugin already loaded: {filePath}");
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
                    Debug.Log($"Loaded plugin: {plugin.PluginName}");
                    return;
                }
                else if (type.IsClass && !type.IsAbstract && type.GetConstructor(Type.EmptyTypes) != null)
                {
                    Debug.LogWarning($"Type {type.FullName} does not implement IGPhysPlugin interface. Skipping.");
                }
                else
                {
                    Debug.LogWarning($"Type {type.FullName} is not a valid plugin type. It must implement IGPhysPlugin.");
                }
            }

            Debug.LogWarning($"No valid plugin found in {filePath}");
        }

        private static void LoadScriptedPlugin(string filePath, Plugin gphysInstance)
        {
            if (_loadedPlugins.ContainsKey(filePath))
            {
                Debug.LogWarning($"Script plugin already loaded: {filePath}");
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

                Debug.Log($"Loaded scripted plugin: {plugin.PluginName}");
            }
            catch (Exception ex)
            {
                Debug.LogError($"Error loading scripted plugin: {filePath}\n{ex}");
            }
        }

        public static void UpdateScriptedPlugins() => _scriptedPlugins.ForEach(plugin => { try { plugin.Update(); } catch (Exception e) { Debug.LogException(e); } });

        public static void UnloadPlugin(string filePath, Plugin gphysInstance)
        {
            if (!_loadedPlugins.TryGetValue(filePath, out var plugin))
            {
                Debug.LogWarning($"Plugin not loaded or already unloaded: {filePath}");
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

            Debug.Log($"Unloaded plugin from: {filePath}");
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
