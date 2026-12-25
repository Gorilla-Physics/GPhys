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
using GPhys.Types.Maps.GoldSrc;

namespace GPhys.Types.Maps.Source
{
    internal sealed class SteamSourceMaps
    {
        internal sealed class Entry
        {
            internal readonly string Path;
            internal readonly string Game;
            internal readonly string Scene;
            internal readonly string Root;
            internal readonly string[] Mounts;
            private readonly SourceContent.Vpk archive;
            private readonly string packedName;

            internal Entry(string path, string game, string scene, string root, string[] mounts,
                SourceContent.Vpk archive = null, string packedName = null)
            {
                Path = path;
                Game = game;
                Scene = scene;
                Root = root;
                Mounts = mounts;
                this.archive = archive;
                this.packedName = packedName;
            }

            internal bool IsAvailable() => archive == null ? File.Exists(Path) : archive.Contains(packedName);

            internal SourceBsp Read() => archive == null ? SourceBsp.Read(Path) :
                SourceBsp.Read(archive.Read(packedName, 512 * 1024 * 1024) ??
                    throw new InvalidDataException($"Could not read {packedName} from the Source map archive."), packedName);
        }
        private static readonly EnumerationOptions recursive = new()
        {
            RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint
        };

        internal static Entry[] Discover() => Discover(SteamGoldSrcMaps.SteamRoots());

        internal static Entry[] Discover(IEnumerable<string> roots)
        {
            var candidates = new List<string>();
            foreach (string library in SteamGoldSrcMaps.SteamLibraries(roots))
            {
                string apps = Path.Combine(library, "steamapps");
                foreach (string folder in new[] { "common", "sourcemods" })
                {
                    var parent = Path.Combine(apps, folder);
                    foreach (var install in Directories(parent))
                    {
                        if (IsGame(install)) candidates.Add(install);
                        candidates.AddRange(Directories(install).Where(IsGame));
                    }
                }
            }

            var result = new List<Entry>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var scenes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var gameDirectories = candidates.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            foreach (string game in gameDirectories)
            {
                try
                {
                    var tokens = MapKeyValues.Tokenize(File.ReadAllText(Path.Combine(game, "gameinfo.txt")));
                    string title = Path.GetFileName(game);
                    int name = tokens.FindIndex(key => key.Equals("game", StringComparison.OrdinalIgnoreCase));
                    if (name >= 0 && name + 1 < tokens.Count && tokens[name + 1] != "{") title = tokens[name + 1];
                    string[] mounts = Mounts(game, gameDirectories, tokens).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
                    var localRoots = new[] { game }.Concat(Directories(Path.Combine(game, "custom")));
                    foreach (string root in localRoots)
                    {
                        string maps = Path.Combine(root, "maps");
                        string[] rootsForMap = new[] { root }.Concat(mounts).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
                        if (Directory.Exists(maps))
                            foreach (string file in Directory.EnumerateFiles(maps, "*.bsp", recursive).OrderBy(path => path, StringComparer.OrdinalIgnoreCase))
                                if (SourceBsp.IsSupported(file)) Add(file, rootsForMap);

                        foreach (string file in Directory.EnumerateFiles(root, "*maps*_dir.vpk").OrderBy(path => path, StringComparer.OrdinalIgnoreCase))
                        {
                            var archive = new SourceContent.Vpk(file);
                            foreach (string nameInArchive in archive.Names.OrderBy(name => name, StringComparer.OrdinalIgnoreCase))
                            {
                                if (!nameInArchive.StartsWith("maps/", StringComparison.OrdinalIgnoreCase) ||
                                    !nameInArchive.EndsWith(".bsp", StringComparison.OrdinalIgnoreCase) ||
                                    nameInArchive.Split('/').Any(part => part is "." or ".." || part.Contains(':')) ||
                                    !SourceBsp.HasSupportedHeader(archive.Read(nameInArchive, 8, prefixOnly: true))) continue;
                                Add(Path.GetFullPath(Path.Combine(root, nameInArchive)), rootsForMap, archive, nameInArchive);
                            }
                        }
                    }

                    void Add(string file, string[] rootsForMap, SourceContent.Vpk archive = null, string packedName = null)
                    {
                        if (!seen.Add(file)) return;
                        string map = Path.GetFileNameWithoutExtension(file);
                        string stem = "source_" + Sanitize(Path.GetFileName(game)) + "_" + Sanitize(map);
                        string scene = stem;
                        for (int i = 2; !scenes.Add(scene); i++) scene = stem + "_" + i;
                        result.Add(new Entry(file, title, scene, game, rootsForMap, archive, packedName));
                    }
                }
                catch (IOException swallowed) { Log.Chatty($"SteamSourceMaps.Discover shrugged off {swallowed.GetType().Name}: {swallowed.Message}"); }
                catch (UnauthorizedAccessException swallowed) { Log.Chatty($"SteamSourceMaps.Discover shrugged off {swallowed.GetType().Name}: {swallowed.Message}"); }
            }
            return result.ToArray();
        }

        private static bool IsGame(string path) => File.Exists(Path.Combine(path, "gameinfo.txt"));

        private static string Sanitize(string value) => new(value.Select(c => char.IsLetterOrDigit(c) || c == '-' ? c : '_').ToArray());

        private static IEnumerable<string> Directories(string path) =>
            Directory.Exists(path) ? Directory.EnumerateDirectories(path, "*", new EnumerationOptions
            { IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint }).OrderBy(value => value, StringComparer.OrdinalIgnoreCase)
                : Enumerable.Empty<string>();

        private static IEnumerable<string> Mounts(string game, string[] installedGames, List<string> tokens)
        {
            string install = Path.GetDirectoryName(game);
            foreach (var custom in Directories(Path.Combine(game, "custom"))) yield return custom;
            yield return game;
            int search = tokens.FindIndex(token => token.Equals("SearchPaths", StringComparison.OrdinalIgnoreCase));
            if (search >= 0 && search + 1 < tokens.Count && tokens[search + 1] == "{")
            {
                for (int i = search + 2; i + 1 < tokens.Count && tokens[i] != "}"; i += 2)
                {
                    string key = tokens[i];
                    string value = tokens[i + 1];
                    if (value is "{" or "}") break;
                    if (i + 2 < tokens.Count && tokens[i + 2].StartsWith("[")) i++;
                    if (!key.Split('+').Any(id => id.Equals("game", StringComparison.OrdinalIgnoreCase) ||
                        id.Equals("mod", StringComparison.OrdinalIgnoreCase))) continue;
                    string path = value.Replace("|gameinfo_path|", game + "/", StringComparison.OrdinalIgnoreCase)
                        .Replace("|all_source_engine_paths|", install + "/", StringComparison.OrdinalIgnoreCase);
                    try { path = Path.GetFullPath(Path.Combine(install, path)); }
                    catch (ArgumentException) { continue; }
                    if (path.EndsWith("*"))
                    {
                        foreach (var folder in Directories(Path.GetDirectoryName(path))) yield return folder;
                        continue;
                    }
                    if (Directory.Exists(path) || path.EndsWith(".vpk", StringComparison.OrdinalIgnoreCase)) yield return path;
                    string leaf = Path.GetFileNameWithoutExtension(path);
                    foreach (string sibling in installedGames.Where(folder => Path.GetFileName(folder).Equals(leaf, StringComparison.OrdinalIgnoreCase)))
                        yield return sibling;
                }
            }
            foreach (var folder in Directories(install).Where(path => IsGame(path) || Path.GetFileName(path) == "platform"))
                yield return folder;
        }
    }
}
