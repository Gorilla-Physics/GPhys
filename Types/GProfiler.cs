using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace GPhys.Types
{
    /// <summary>
    /// Performs lightweight profiling of methods and code sections.
    /// Easy to integrate: GProfiler.Start("Name"); ... GProfiler.Stop("Name");
    /// Reports are logged to file with section headers.
    /// </summary>
    public static class GProfiler
    {
        private class ProfileData
        {
            public Stopwatch Watch = new Stopwatch();
            public int CallCount = 0;
            public double TotalTime = 0; // seconds
            public double WorstTime = 0; // seconds
        }

        private static readonly Dictionary<string, ProfileData> _profiles = new Dictionary<string, ProfileData>();
        private static readonly object _lock = new object();
        private static readonly string _logPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "GProfiler.log");

        /// <summary>
        /// Starts profiling a section with the given name.
        /// </summary>
        public static void Start(string name)
        {
            lock (_lock)
            {
                if (!_profiles.TryGetValue(name, out var data))
                {
                    data = new ProfileData();
                    _profiles[name] = data;
                }

                if (data.Watch.IsRunning)
                    throw new InvalidOperationException($"Profiler for '{name}' already started without stopping.");

                data.Watch.Restart();
            }
        }

        /// <summary>
        /// Stops profiling a section with the given name and records the result.
        /// </summary>
        public static void Stop(string name)
        {
            lock (_lock)
            {
                if (!_profiles.TryGetValue(name, out var data) || !data.Watch.IsRunning)
                    throw new InvalidOperationException($"Profiler for '{name}' was not started.");

                data.Watch.Stop();

                double elapsed = data.Watch.Elapsed.TotalSeconds;
                data.CallCount++;
                data.TotalTime += elapsed;
                if (elapsed > data.WorstTime)
                    data.WorstTime = elapsed;
            }
        }

        /// <summary>
        /// Clears all profiling data.
        /// </summary>
        public static void Reset()
        {
            lock (_lock)
            {
                _profiles.Clear();
            }
        }

        /// <summary>
        /// Returns a summary of all profiling results as a string.
        /// </summary>
        public static string Report()
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== GProfiler Report ===");

            foreach (var kvp in _profiles)
            {
                string name = kvp.Key;
                ProfileData data = kvp.Value;
                double avg = data.CallCount > 0 ? data.TotalTime / data.CallCount : 0;

                sb.AppendLine(
                    $"{name} | Calls: {data.CallCount} | Total: {data.TotalTime:F6}s | " +
                    $"Avg: {avg:F6}s | Worst: {data.WorstTime:F6}s");
            }

            return sb.ToString();
        }

        /// <summary>
        /// Writes the report to the GProfiler.log file, appending a new section.
        /// </summary>
        public static void SaveReport(string sectionName = null)
        {
            lock (_lock)
            {
                var sb = new StringBuilder();
                sb.AppendLine();
                sb.AppendLine("====================================================");
                sb.AppendLine($"GProfiler Section: {sectionName ?? "Unnamed"}");
                sb.AppendLine($"Timestamp: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
                sb.AppendLine("====================================================");
                sb.AppendLine(Report());

                File.AppendAllText(_logPath, sb.ToString());
            }
        }
    }
}
