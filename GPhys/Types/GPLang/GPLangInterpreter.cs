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
using UnityEngine;

namespace GPhys.Types.GPLang
{
    public class GPhysAddonInterpreter : IGPhysPlugin
    {
        private readonly PluginStatement _plugin;
        private Plugin _gphysInstance;

        public GPhysAddonInterpreter(PluginStatement plugin) => _plugin = plugin;

        public string PluginName => _plugin.Name;
        public string Version => _plugin.Version;

        public void Initialize(Plugin gphysInstance)
        {
            _gphysInstance = gphysInstance;
            ExecuteBlock(_plugin.Initialize);
        }

        public void RegisterSpawnables() => ExecuteBlock(_plugin.RegisterSpawnables);

        public void OnGUI() => ExecuteBlock(_plugin.OnGUI);

        public void Update() => ExecuteBlock(_plugin.Update);

        public void Cleanup() => ExecuteBlock(_plugin.Cleanup);

        private void ExecuteBlock(List<Statement> statements)
        {
            foreach (var stmt in statements)
                Execute(stmt);
        }

        private void Execute(Statement stmt)
        {
            switch (stmt)
            {
                case PrintStatement p:
                    Debug.Log($"[{PluginName}] {p.Message}");
                    break;

                case CallStatement c:
                    try
                    {
                        InvokeCall(c.MethodPath, c.Args.ToArray());
                    }
                    catch (Exception e)
                    {
                        Debug.LogError($"[{PluginName}] Call failed: {c.MethodPath} → {e.Message}");
                    }
                    break;
            }
        }

        private void InvokeCall(string methodPath, object[] args)
        {
            string[] parts = methodPath.Split('.');
            if (parts.Length == 0) return;

            object target = null;

            if (parts[0] == "GameObject")
            {
                if (parts[1] == "Find" && args.Length == 1 && args[0] is string name)
                {
                    target = GameObject.Find(name);
                    return;
                }
            }

            if (parts.Length == 2 && target != null)
            {
                var method = target.GetType().GetMethod(parts[1]);
                method?.Invoke(target, args);
            }
        }
    }
}
