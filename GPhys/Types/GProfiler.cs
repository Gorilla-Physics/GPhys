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

using GPhys; // For Plugin
using GPhys.Abstracts; // For GNPC
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GPhys.Types
{
    public class GProfiler : Singleton<GProfiler>
    {
        private class Entry
        {
            public int Count;
            public double Total;
            public double Worst;
            public double Current;
            public bool Running;
            public DateTime Start;
        }

        private static readonly Dictionary<string, Entry> _sections = new Dictionary<string, Entry>();
        private static readonly List<string> _logs = new List<string>();

        private static bool _visible;
        private Vector2 _scrollA;
        private Vector2 _scrollB;
        private Vector2 _scrollC;

        public void Init() => Application.logMessageReceived += HandleLog;

        public void OnDestroy() => Application.logMessageReceived -= HandleLog;

        public void Update()
        {
            if (Keyboard.current.f12Key.wasPressedThisFrame)
                _visible = !_visible;
        }

        public static void Begin(string name)
        {
            if (!_sections.TryGetValue(name, out var e))
            {
                e = new Entry();
                _sections[name] = e;
            }

            if (e.Running) return;

            e.Running = true;
            e.Start = DateTime.UtcNow;
        }

        public static void End(string name)
        {
            if (!_sections.TryGetValue(name, out var e)) return;
            if (!e.Running) return;

            e.Running = false;

            var span = (DateTime.UtcNow - e.Start).TotalMilliseconds;
            e.Current = span;
            e.Count++;
            e.Total += span;

            if (span > e.Worst)
                e.Worst = span;
        }

        private void HandleLog(string msg, string stack, LogType type)
        {
            _logs.Add($"{type}: {msg}");
            if (_logs.Count > 200)
                _logs.RemoveAt(0);
        }

        public void OnGUI()
        {
            if (!_visible) return;

            GUI.Box(new Rect(10, 10, 900, 350), "");

            GUILayout.BeginArea(new Rect(20, 20, 880, 330));
            GUILayout.BeginHorizontal();

            // Performance Section
            GUILayout.BeginVertical(GUILayout.Width(280));
            GUILayout.Label("Performance");
            _scrollA = GUILayout.BeginScrollView(_scrollA);

            foreach (var kv in _sections)
            {
                var e = kv.Value;
                double avg = e.Count > 0 ? e.Total / e.Count : 0;
                GUILayout.Label(
                    $"{kv.Key}\n" +
                    $"Calls: {e.Count}\n" +
                    $"Last: {e.Current:F3} ms\n" +
                    $"Avg:  {avg:F3} ms\n" +
                    $"Worst:{e.Worst:F3} ms\n");
            }

            GUILayout.EndScrollView();
            GUILayout.EndVertical();

            // Console Section
            GUILayout.BeginVertical(GUILayout.Width(280));
            GUILayout.Label("Console");
            _scrollB = GUILayout.BeginScrollView(_scrollB);

            for (int i = 0; i < _logs.Count; i++)
                GUILayout.Label(_logs[i]);

            GUILayout.EndScrollView();
            GUILayout.EndVertical();

            // Game State Section
            GUILayout.BeginVertical(GUILayout.Width(300));
            GUILayout.Label("Game State");
            _scrollC = GUILayout.BeginScrollView(_scrollC);

            // Show object and GNPC counts
            int objCount = Plugin.Instance?.createdObjects?.Count ?? 0;
            int gnpcCount = Plugin.SpawnedGNPCs_GNPCType?.Count ?? 0;
            GUILayout.Label($"Spawned Objects: {objCount}");
            GUILayout.Label($"Spawned GNPCs: {gnpcCount}");
            GNPC.globalDisableThinking = GUILayout.Toggle(GNPC.globalDisableThinking, "Disable thinking");

            // Show GNPC health and state summary
            if (Plugin.SpawnedGNPCs_GNPCType != null && Plugin.SpawnedGNPCs_GNPCType.Count > 0)
            {
                GUILayout.Label("GNPCs:");
                foreach (var gnpc in Plugin.SpawnedGNPCs_GNPCType)
                {
                    if (gnpc == null) continue;
                    GUILayout.Label(
                        $"{gnpc.gameObject.name} | Health: {gnpc.CurrentHealth:F1}/{gnpc.maxHealth:F1} | " +
                        $"State: {gnpc.GetCurrentState()} | Dead: {gnpc.IsDead} | Grounded: {gnpc.IsGrounded}");
                    gnpc.disableThinking = GUILayout.Toggle(gnpc.disableThinking, "  Disable thinking for this GNPC");
                }
            }
            else
            {
                GUILayout.Label("No GNPCs spawned.");
            }

            GUILayout.EndScrollView();
            GUILayout.EndVertical();

            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }
    }
}
