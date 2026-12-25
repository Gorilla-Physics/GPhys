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
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace GPhys.Types.Maps.GoldSrc
{
    internal sealed class SteamGoldSrcMaps
    {
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int RegGetValueW(IntPtr key, string subKey, string name, uint flags, IntPtr type,
            StringBuilder data, ref uint bytes);

        internal string InstallDirectory { get; }
        internal string[] GameDirectories { get; }
        internal string[] Maps { get; }
        private readonly Dictionary<string, string> contentRoots = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, string> sceneNames = new(StringComparer.OrdinalIgnoreCase);

        private SteamGoldSrcMaps(string install)
        {
            install = Path.GetFullPath(install);
            InstallDirectory = install;
            GameDirectories = new[] { Path.Combine(install, "valve_addon"), Path.Combine(install, "valve") }
                .Where(Directory.Exists).ToArray();
            if (!Directory.Exists(install))
            {
                Maps = Array.Empty<string>();
                return;
            }
            var options = new EnumerationOptions
            {
                RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint,
                MatchCasing = MatchCasing.CaseInsensitive
            };
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Maps = Directory.EnumerateFiles(install, "*.bsp", options).Where(path => Path.GetExtension(path).Equals(".bsp", StringComparison.OrdinalIgnoreCase))
                .OrderBy(path => Array.IndexOf(GameDirectories, ContentRoot(path)) is int priority && priority >= 0 ? priority : int.MaxValue)
                .ThenBy(path => Path.GetRelativePath(install, path), StringComparer.OrdinalIgnoreCase).Where(path =>
                {
                    string root = ContentRoot(path);
                    string title = Path.GetFileNameWithoutExtension(path);
                    bool baseGame = GameDirectories.Contains(root, StringComparer.OrdinalIgnoreCase);
                    string group = baseGame ? "" : Path.GetRelativePath(InstallDirectory, root);
                    string mapsFolder = Path.Combine(root, "maps");
                    string relative = Path.GetRelativePath(Directory.Exists(mapsFolder) ? mapsFolder : root, Path.GetDirectoryName(path));
                    string prefix = relative == "." ? group : Path.Combine(group, relative);
                    string scene = GoldSrcRoom.ScenePrefix + (prefix.Length == 0 ? title : MakeScenePart(prefix) + "_" + title);
                    if (!seen.Add(scene))
                    {
                        if (baseGame && prefix.Length == 0) return false;
                        string stem = scene;
                        for (int i = 2; !seen.Add(scene = stem + "_" + i); i++) { }
                    }
                    contentRoots.Add(path, root);
                    sceneNames.Add(path, scene);
                    return true;
                }).ToArray();
        }

        private string ContentRoot(string map)
        {
            string mapFolder = Path.GetDirectoryName(map);
            for (string dir = mapFolder; !string.IsNullOrEmpty(dir) && !dir.Equals(InstallDirectory, StringComparison.OrdinalIgnoreCase);
                dir = Path.GetDirectoryName(dir))
                if (Path.GetFileName(dir).Equals("maps", StringComparison.OrdinalIgnoreCase))
                    return Path.GetDirectoryName(dir);
            return mapFolder;
        }

        private static string MakeScenePart(string text) => new(text.Select(c => char.IsLetterOrDigit(c) || c is '-' or '_' ? c : '_').ToArray());

        internal string[] AssetDirectories(string path)
        {
            string root = contentRoots[path];
            if (GameDirectories.Contains(root, StringComparer.OrdinalIgnoreCase)) return GameDirectories;
            return new[] { root + "_addon", root, Path.GetDirectoryName(path) }.Concat(GameDirectories)
                .Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        }

        internal string SceneName(string path) => sceneNames[path];

        internal string Collection(string path)
        {
            string root = contentRoots[path];
            if (GameDirectories.Contains(root, StringComparer.OrdinalIgnoreCase)) return "Half-Life";
            return Path.GetFileName(root).ToLowerInvariant() switch
            {
                "bshift" => "Blue Shift",
                "gearbox" => "Opposing Force",
                _ => "Half-Life – " + Path.GetRelativePath(InstallDirectory, root)
            };
        }

        internal string Transition(string path, string destination)
        {
            string source = contentRoots[path];
            string localFolder = Path.GetDirectoryName(path);
            string target = Path.GetFileNameWithoutExtension(destination);
            var matches = Maps.Where(map => Path.GetFileNameWithoutExtension(map).Equals(target, StringComparison.OrdinalIgnoreCase)).ToArray();
            return matches.FirstOrDefault(map => Path.GetDirectoryName(map).Equals(localFolder, StringComparison.OrdinalIgnoreCase)) ??
                matches.FirstOrDefault(map => contentRoots[map].Equals(source, StringComparison.OrdinalIgnoreCase)) ??
                matches.FirstOrDefault();
        }

        internal static SteamGoldSrcMaps Discover() => Discover(SteamRoots());

        internal static List<string> SteamRoots()
        {
            var roots = new List<string>();
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                foreach (var path in new[]
                {
                    GetSteamPath(unchecked((int)0x80000001), @"Software\Valve\Steam", "SteamPath"),
                    GetSteamPath(unchecked((int)0x80000002), @"SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath"),
                    GetSteamPath(unchecked((int)0x80000002), @"SOFTWARE\Valve\Steam", "InstallPath")
                })
                    if (!string.IsNullOrWhiteSpace(path)) roots.Add(path);
                roots.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam"));
            }
            else
            {
                string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                roots.Add(Path.Combine(home, ".steam", "steam"));
                roots.Add(Path.Combine(home, ".local", "share", "Steam"));
                roots.Add(Path.Combine(home, "Library", "Application Support", "Steam"));
            }
            return roots;
        }

        private static string GetSteamPath(int key, string subKey, string name)
        {
            var data = new StringBuilder(1024);
            uint bytes = 2 * (uint)data.Capacity;
            const uint readString = 2;
            return RegGetValueW(new IntPtr(key), subKey, name, readString, IntPtr.Zero, data, ref bytes) == 0
                ? data.ToString() : null;
        }

        internal static HashSet<string> SteamLibraries(IEnumerable<string> steamRoots)
        {
            var libraries = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var steam in steamRoots)
            {
                libraries.Add(steam);
                var file = Path.Combine(steam, "steamapps", "libraryfolders.vdf");
                if (!File.Exists(file)) continue;
                var tokens = MapKeyValues.Tokenize(File.ReadAllText(file));
                for (int i = 0; i < tokens.Count - 1; i++)
                {
                    if (tokens[i].Equals("path", StringComparison.OrdinalIgnoreCase) ||
                        (int.TryParse(tokens[i], out _) && Path.IsPathRooted(tokens[i + 1])))
                    {
                        var path = tokens[i + 1];
                        if (Path.IsPathRooted(path)) libraries.Add(path);
                    }
                }
            }
            return libraries;
        }

        internal static SteamGoldSrcMaps Discover(IEnumerable<string> steamRoots)
        {
            foreach (var library in SteamLibraries(steamRoots))
            {
                string apps = Path.Combine(library, "steamapps");
                string manifest = Path.Combine(apps, "appmanifest_70.acf");
                if (!File.Exists(manifest)) continue;
                var tokens = MapKeyValues.Tokenize(File.ReadAllText(manifest));
                int key = tokens.FindIndex(token => token.Equals("installdir", StringComparison.OrdinalIgnoreCase));
                if (key < 0 || key + 1 >= tokens.Count) continue;
                string folder = tokens[key + 1];
                if (folder is "." or ".." || folder.IndexOfAny(new[] { '/', '\\', ':' }) >= 0) continue;
                var install = new SteamGoldSrcMaps(Path.Combine(apps, "common", folder));
                if (install.Maps.Length != 0) return install;
            }
            return null;
        }
    }
}
