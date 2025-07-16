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
        
        private static void LoadPluginFromFile(string filePath, Plugin gphysInstance)
        {
            Assembly assembly = Assembly.LoadFrom(filePath);
            
            foreach (Type type in assembly.GetTypes())
            {
                if (typeof(IGPhysPlugin).IsAssignableFrom(type) && !type.IsInterface && !type.IsAbstract)
                {
                    IGPhysPlugin plugin = (IGPhysPlugin)Activator.CreateInstance(type);
                    gphysInstance.RegisterCustomPlugin(plugin);
                    Debug.Log($"Loaded plugin: {plugin.PluginName} (Version: {plugin.Version})");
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
        }
    }
}
