using System;
using System.IO;
using System.Reflection;
using System.Collections.Generic;
using UnityEngine;
using GPhys.Types.Abstracts;

namespace GPhys.Types
{
    public static class PluginLoader
    {
        private static readonly Dictionary<string, PluginLoadContext> _loadContexts = new Dictionary<string, PluginLoadContext>();
        private static readonly Dictionary<string, IGPhysPlugin> _loadedPlugins = new Dictionary<string, IGPhysPlugin>();

        public static void LoadPluginsFromDirectory(string directoryPath, Plugin gphysInstance)
        {
            if (!Directory.Exists(directoryPath))
            {
                Debug.LogWarning($"Plugin directory does not exist: {directoryPath}");
                Directory.CreateDirectory(directoryPath);
                return;
            }

            string[] pluginFiles = Directory.GetFiles(directoryPath, "*.dll", SearchOption.AllDirectories);

            foreach (string pluginFile in pluginFiles)
            {
                try
                {
                    LoadPluginFromFile(pluginFile, gphysInstance);
                }
                catch (Exception e)
                {
                    Debug.LogError($"Failed to load plugin from {pluginFile}: {e.Message}");
                }
            }
        }

        public static bool isAddonInstalled(string directoryPath, string addonName)
        {
            string[] pluginFiles = Directory.GetFiles(directoryPath, "*.dll", SearchOption.AllDirectories);
            foreach (string pluginFile in pluginFiles)
            {
                if (Path.GetFileNameWithoutExtension(pluginFile).Equals(addonName, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        public static bool isCleanupImplemented(string directoryPath, string addonName) // check if the cleanup function has any content, if it doesnt, return false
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
            if (_loadContexts.ContainsKey(filePath))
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

        public static void UnloadPlugin(string filePath, Plugin gphysInstance)
        {
            if (!_loadContexts.TryGetValue(filePath, out var loadContext) || !_loadedPlugins.TryGetValue(filePath, out var plugin))
            {
                Debug.LogWarning($"Plugin not loaded or already unloaded: {filePath}");
                return;
            }

            gphysInstance.UnregisterCustomPlugin(plugin);

            _loadedPlugins.Remove(filePath);
            _loadContexts.Remove(filePath);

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
