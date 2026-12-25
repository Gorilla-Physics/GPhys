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
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace GPhys.Types
{
    public static class PerfProbe
    {
        public static readonly GConsole.ConVar gphys_perf_probes = new("gphys_perf_probes", "0",
            "Time and log slow AI/effect work (1 = on).");
        public const double SlowMs = 4.0;

        public struct Stat { public int Count; public double Total, Max; }
        private static readonly Dictionary<string, Stat> stats = new();

        public static bool Active => TestMode.Enabled || gphys_perf_probes.GetBool();

        public readonly struct Scope : IDisposable
        {
            private readonly string name;
            private readonly long start;
            internal Scope(string name) { this.name = name; start = name != null ? Stopwatch.GetTimestamp() : 0; }

            public void Dispose()
            {
                if (name == null) return;
                double ms = (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency;
                Record(name, ms);
            }
        }

        public static Scope Time(string name) => new(Active ? name : null);

        public static void Record(string name, double ms)
        {
            stats.TryGetValue(name, out var s);
            s.Count++; s.Total += ms; if (ms > s.Max) s.Max = ms;
            stats[name] = s;
            if (ms >= SlowMs) Log.Info($"[Perf] {name} took {ms:0.0} ms");
        }

        public static IEnumerable<(string Name, Stat Stat)> All() => stats.Select(kv => (kv.Key, kv.Value)).OrderByDescending(s => s.Value.Max);

        public static void Reset() => stats.Clear();
    }
}
