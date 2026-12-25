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
using MoonSharp.Interpreter;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Rendering;

namespace GPhys.Types.Lua
{
    internal sealed class GLuaNames
    {
        static readonly string[] Order = { ".prefab", ".fbx", ".obj", ".mat", ".png", ".tga", ".jpg", ".jpeg", ".wav", ".mp3", ".ogg" };

        readonly string root;
        readonly Dictionary<string, List<string>> byName = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        internal readonly string[] All;

        internal GLuaNames(IEnumerable<string> paths, string root = "")
        {
            this.root = root;
            All = paths.Select(p => p.ToLowerInvariant()).OrderBy(n => n, StringComparer.Ordinal).ToArray();
            foreach (string path in All)
            {
                string file = path.Substring(path.LastIndexOf('/') + 1), bare = Path.GetFileNameWithoutExtension(file);
                Note(file, path);
                if (bare != file) Note(bare, path);
            }
        }

        void Note(string key, string path)
        {
            if (!byName.TryGetValue(key, out var list)) byName[key] = list = new List<string>(1);
            list.Add(path);
        }

        internal string Short(string path) => root.Length > 0 && path.StartsWith(root) ? path.Substring(root.Length) : path;

        internal IEnumerable<string> Matches(string name)
        {
            name = (name ?? "").Replace('\\', '/').Trim().Trim('/').ToLowerInvariant();
            if (name.Length == 0 || !byName.TryGetValue(name.Substring(name.LastIndexOf('/') + 1), out var list)) return Enumerable.Empty<string>();
            var found = list.AsEnumerable();
            if (name.Contains('/'))
            {
                string bare = Short(name);
                found = found.Where(p => ("/" + p).EndsWith("/" + bare) || ("/" + p.Substring(0, p.Length - Path.GetExtension(p).Length)).EndsWith("/" + bare));
            }
            return found.OrderBy(p => Short(p) == name ? 0 : 1).ThenBy(p => { int i = Array.IndexOf(Order, Path.GetExtension(p)); return i < 0 ? Order.Length : i; });
        }
    }

    internal sealed class GLuaFiles
    {
        const int WIDEST = 8192, MOST_POINTS = 2000000;

        readonly GLuaAddon addon;
        readonly Dictionary<string, GLuaFile> files = new Dictionary<string, GLuaFile>(StringComparer.Ordinal);
        readonly Dictionary<string, (string stamp, UnityEngine.Object thing)> loaded = new Dictionary<string, (string stamp, UnityEngine.Object thing)>(StringComparer.Ordinal);
        readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>();
        readonly List<GameObject> spawned = new List<GameObject>();
        readonly Dictionary<string, (AssetBundle bundle, GLuaNames names)> bundles = new Dictionary<string, (AssetBundle bundle, GLuaNames names)>(StringComparer.Ordinal);
        GLuaNames names = new GLuaNames(Array.Empty<string>());
        string looks = "";
        Transform cupboard;

        internal GLuaFiles(GLuaAddon addon) => this.addon = addon;

        static bool Is(string path, params string[] kinds) => Array.IndexOf(kinds, Path.GetExtension(path)) >= 0;
        static bool IsPicture(string path) => Is(path, ".png", ".jpg", ".jpeg");

        internal void Use(List<GLuaFile> list)
        {
            files.Clear();
            foreach (var file in list) files[file.Name.ToLowerInvariant()] = file;
            names = new GLuaNames(files.Keys);
            looks = string.Join("|", files.Where(f => IsPicture(f.Key) || Is(f.Key, ".mtl")).OrderBy(f => f.Key, StringComparer.Ordinal).Select(f => f.Key + f.Value.Stamp));
        }

        internal IEnumerable<string> All => names.All.Concat(Bundles().SelectMany(b => b.names.All));
        internal IEnumerable<string> BundleFiles => files.Values.Where(f => Is(f.Name.ToLowerInvariant(), ".bundle")).Select(f => f.Name);
        internal bool Has(string name) => names.Matches(name).Any() || Bundles().Any(b => b.names.Matches(name).Any());
        internal void Spawned(GameObject thing)
        {
            spawned.RemoveAll(s => !s);
            spawned.Add(thing);
        }

        internal UnityEngine.Object Find(string name, Type type, out string path)
        {
            path = null;
            if (files.Count == 0) return null;
            var clock = Stopwatch.StartNew();
            try
            {
                foreach (string match in names.Matches(name))
                    if (Load(match, type) is { } thing && thing)
                    {
                        path = match;
                        return thing;
                    }
                foreach (var (bundle, inside) in Bundles())
                    foreach (string match in inside.Matches(name))
                        if (bundle.LoadAsset(match, type ?? typeof(UnityEngine.Object)) is { } asset && asset)
                        {
                            path = match;
                            return asset;
                        }
                return null;
            }
            finally { if (addon.Script.Deadline != 0) addon.Script.Deadline += clock.ElapsedTicks; }
        }

        internal string Text(string name)
        {
            foreach (string match in names.Matches(name))
                if (Is(match, ".txt", ".json"))
                    using (var reader = new StreamReader(new MemoryStream(Bytes(match)), Encoding.UTF8)) return reader.ReadToEnd();
            return null;
        }

        byte[] Bytes(string path)
        {
            try { return files[path].Read(); }
            catch (Exception e) when (e is IOException || e is InvalidDataException || e is UnauthorizedAccessException) { throw new ScriptRuntimeException($"couldnt read {path}, its broken or something else has it open"); }
        }

        T Own<T>(T thing) where T : UnityEngine.Object
        {
            owned.Add(thing);
            return thing;
        }

        UnityEngine.Object Once(string key, string stamp, Func<UnityEngine.Object> make)
        {
            if (loaded.TryGetValue(key, out var had) && had.thing && had.stamp == stamp) return had.thing;
            var thing = make();
            loaded[key] = (stamp, thing);
            return thing;
        }

        UnityEngine.Object Load(string path, Type type)
        {
            bool Wants(Type kind) => type == null || type.IsAssignableFrom(kind);
            string stamp = files[path].Stamp;
            if (IsPicture(path))
            {
                if (Wants(typeof(Texture2D))) return Once(path, stamp, () => Picture(path));
                if (type != typeof(Sprite)) return null;
                return Once(path + " sprite", stamp, () =>
                {
                    var picture = (Texture2D)Load(path, typeof(Texture2D));
                    return Own(Sprite.Create(picture, new Rect(0, 0, picture.width, picture.height), Vector2.one * .5f));
                });
            }
            if (Is(path, ".wav", ".ogg", ".mp3")) return Wants(typeof(AudioClip)) ? Once(path, stamp, () => Sound(path)) : null;
            if (Is(path, ".txt", ".json")) return Wants(typeof(TextAsset)) ? Once(path, stamp, () => Own(new TextAsset(Text(path)) { name = Path.GetFileNameWithoutExtension(path) })) : null;
            if (!Is(path, ".obj") || !Wants(typeof(GameObject)) && !Wants(typeof(Mesh)) && !Wants(typeof(Material))) return null;
            var model = (GameObject)Once(path, stamp + looks, () => Model(path));
            if (Wants(typeof(GameObject))) return model;
            return type == typeof(Material) ? model.GetComponent<MeshRenderer>().sharedMaterial : model.GetComponent<MeshFilter>().sharedMesh;
        }

        Texture2D Picture(string path)
        {
            var bytes = Bytes(path);
            var (width, height) = SizeOf(bytes);
            if (width <= 0 || height <= 0) throw new ScriptRuntimeException($"{path} isnt really a picture");
            if (width > WIDEST || height > WIDEST) throw new ScriptRuntimeException($"{path} is {width}x{height}, {WIDEST} is the most");
            var picture = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = Path.GetFileNameWithoutExtension(path) };
            if (!picture.LoadImage(bytes))
            {
                UnityEngine.Object.Destroy(picture);
                throw new ScriptRuntimeException($"{path} isnt really a picture");
            }
            return Own(picture);
        }

        internal static (int width, int height) SizeOf(byte[] b)
        {
            if (b.Length > 24 && b[0] == 0x89 && b[1] == 'P' && b[2] == 'N' && b[3] == 'G')
                return (b[16] << 24 | b[17] << 16 | b[18] << 8 | b[19], b[20] << 24 | b[21] << 16 | b[22] << 8 | b[23]);
            if (b.Length < 4 || b[0] != 0xFF || b[1] != 0xD8) return (0, 0);
            for (int i = 2; i + 8 < b.Length;)
            {
                if (b[i] != 0xFF) { i++; continue; }
                int kind = b[i + 1];
                if (kind == 0xFF) { i++; continue; }
                if (kind >= 0xC0 && kind <= 0xCF && kind != 0xC4 && kind != 0xC8 && kind != 0xCC) return (b[i + 7] << 8 | b[i + 8], b[i + 5] << 8 | b[i + 6]);
                i += kind == 1 || kind >= 0xD0 && kind <= 0xD8 ? 2 : 2 + Math.Max(2, b[i + 2] << 8 | b[i + 3]);
            }
            return (0, 0);
        }

        AudioClip Sound(string path)
        {
            string disk = files[path].OnDisk, kind = Path.GetExtension(path), detour = null;
            try
            {
                if (disk == null)
                {
                    detour = disk = Path.Combine(Application.temporaryCachePath, $"gphys lua {Guid.NewGuid():N}{kind}");
                    File.WriteAllBytes(detour, Bytes(path));
                }
                var type = kind == ".wav" ? AudioType.WAV : kind == ".mp3" ? AudioType.MPEG : AudioType.OGGVORBIS;
                using var request = UnityWebRequestMultimedia.GetAudioClip(new Uri(Path.GetFullPath(disk)).AbsoluteUri, type);
                ((DownloadHandlerAudioClip)request.downloadHandler).streamAudio = false;
                var going = request.SendWebRequest();
                var clock = Stopwatch.StartNew();
                while (!going.isDone && clock.ElapsedMilliseconds < 10000) Thread.Sleep(1);
                var clip = going.isDone && request.result == UnityWebRequest.Result.Success ? DownloadHandlerAudioClip.GetContent(request) : null;
                if (!clip || clip.samples <= 0) throw new ScriptRuntimeException($"{path} isnt a sound unity can read");
                clip.name = Path.GetFileNameWithoutExtension(path);
                return Own(clip);
            }
            catch (IOException) { throw new ScriptRuntimeException($"couldnt read {path}"); }
            finally
            {
                try { if (detour != null) File.Delete(detour); }
                catch (IOException e) { Log.Chatty($"left a sound behind: {e.Message}"); }
            }
        }

        GameObject Model(string path)
        {
            string folder = path.Substring(0, path.LastIndexOf('/') + 1);
            var looksLike = new Dictionary<string, Material>();
            string Near(string name)
            {
                name = name.Replace('\\', '/');
                if (names.Matches(folder + name).FirstOrDefault() is { } beside) return beside;
                for (;;)
                {
                    if (names.Matches(name).FirstOrDefault() is { } found) return found;
                    int slash = name.IndexOf('/');
                    if (slash < 0) return null;
                    name = name.Substring(slash + 1);
                }
            }

            var points = new List<Vector3>();
            var spots = new List<Vector2>();
            var ways = new List<Vector3>();
            var outPoints = new List<Vector3>();
            var outSpots = new List<Vector2>();
            var outWays = new List<Vector3>();
            var corners = new Dictionary<(int, int, int), int>();
            var sides = new List<(string look, List<int> triangles)>();
            List<int> side = null;
            string look = "";
            bool flat = false, smooth = false;
            int line = 0, face = 0;

            float Number(string text) => float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float n) && !float.IsNaN(n) && !float.IsInfinity(n) ? n : throw new ScriptRuntimeException($"{path} line {line}: '{GLuaPermission.Clean(text, 20)}' isnt a number");
            int Index(string text, int count, bool needed)
            {
                if (text.Length == 0 && !needed) return -1;
                int i = int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) ? n < 0 ? count + n : n - 1 : -1;
                return i >= 0 && i < count ? i : throw new ScriptRuntimeException($"{path} line {line} points at something that isnt there");
            }
            using (var reader = new StreamReader(new MemoryStream(Bytes(path)), Encoding.UTF8))
                for (string text; (text = reader.ReadLine()) != null;)
                {
                    line++;
                    var words = text.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                    if (words.Length < 2) continue;
                    string rest = text.Trim().Substring(words[0].Length).Trim();
                    void Needs(int n) { if (words.Length <= n) throw new ScriptRuntimeException($"{path} line {line} stops halfway"); }
                    switch (words[0])
                    {
                        case "v": Needs(3); points.Add(new Vector3(-Number(words[1]), Number(words[2]), Number(words[3]))); break;
                        case "vt": Needs(2); spots.Add(new Vector2(Number(words[1]), Number(words[2]))); break;
                        case "vn": Needs(3); ways.Add(new Vector3(-Number(words[1]), Number(words[2]), Number(words[3]))); break;
                        case "mtllib":
                            if (Near(rest) is { } library && Is(library, ".mtl")) ReadLooks(library, looksLike, Near);
                            break;
                        case "s": smooth = rest != "off" && rest != "0"; break;
                        case "usemtl": look = rest; side = null; break;
                        case "f":
                            if (words.Length < 4) break;
                            if (side == null)
                            {
                                side = sides.Find(s => s.look == look).triangles;
                                if (side == null) sides.Add((look, side = new List<int>()));
                            }
                            var ring = new int[words.Length - 1];
                            face++;
                            for (int i = 0; i < ring.Length; i++)
                            {
                                var bits = words[i + 1].Split('/');
                                var key = (Index(bits[0], points.Count, true), Index(bits.Length > 1 ? bits[1] : "", spots.Count, false), Index(bits.Length > 2 ? bits[2] : "", ways.Count, false));
                                if (key.Item3 < 0 && !smooth) key.Item3 = -1 - face;
                                if (!corners.TryGetValue(key, out ring[i]))
                                {
                                    corners[key] = ring[i] = outPoints.Count;
                                    outPoints.Add(points[key.Item1]);
                                    outSpots.Add(key.Item2 < 0 ? Vector2.zero : spots[key.Item2]);
                                    outWays.Add(key.Item3 < 0 ? Vector3.zero : ways[key.Item3]);
                                    flat |= key.Item3 < 0;
                                }
                            }
                            for (int i = 2; i < ring.Length; i++) side.AddRange(new[] { ring[0], ring[i], ring[i - 1] });
                            break;
                    }
                    if (points.Count > MOST_POINTS || outPoints.Count > MOST_POINTS) throw new ScriptRuntimeException($"{path} has over {MOST_POINTS} points");
                }
            if (sides.Count == 0) throw new ScriptRuntimeException($"{path} has no faces in it");

            var mesh = Own(new Mesh { name = Path.GetFileNameWithoutExtension(path), indexFormat = outPoints.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 });
            mesh.SetVertices(outPoints);
            mesh.SetUVs(0, outSpots);
            mesh.subMeshCount = sides.Count;
            for (int i = 0; i < sides.Count; i++) mesh.SetTriangles(sides[i].triangles, i);
            if (flat) mesh.RecalculateNormals();
            else mesh.SetNormals(outWays);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();

            if (!cupboard)
            {
                cupboard = new GameObject($"lua models {addon.FileName}").transform;
                cupboard.gameObject.SetActive(false);
                UnityEngine.Object.DontDestroyOnLoad(cupboard.gameObject);
            }
            var model = Own(new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer)));
            model.transform.SetParent(cupboard, false);
            model.GetComponent<MeshFilter>().sharedMesh = mesh;
            Material plain = null;
            model.GetComponent<MeshRenderer>().sharedMaterials = sides.Select(s =>
            {
                if (looksLike.TryGetValue(s.look, out var material)) return material;
                return plain ??= Look(Color.white, names.Matches(folder + mesh.name).FirstOrDefault(IsPicture));
            }).ToArray();
            return model;
        }

        void ReadLooks(string path, Dictionary<string, Material> into, Func<string, string> near)
        {
            string name = null, picture = null;
            var color = Color.white;
            void Finish()
            {
                if (name != null) into[name] = Look(color, picture);
                picture = null;
                color = Color.white;
            }
            using var reader = new StringReader(Encoding.UTF8.GetString(Bytes(path)));
            for (string text; (text = reader.ReadLine()) != null;)
            {
                var words = text.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (words.Length < 2) continue;
                string rest = text.Trim().Substring(words[0].Length).Trim();
                if (words[0] == "newmtl")
                {
                    Finish();
                    name = rest;
                }
                else if (words[0] == "Kd" && words.Length > 3)
                {
                    float Part(int i) => float.TryParse(words[i], NumberStyles.Float, CultureInfo.InvariantCulture, out float n) && !float.IsNaN(n) ? Mathf.Clamp01(n) : 1f;
                    color = new Color(Part(1), Part(2), Part(3));
                }
                else if (words[0] == "map_Kd") picture = near(rest) ?? near(words[words.Length - 1]);
                if (picture != null && !IsPicture(picture)) picture = null;
            }
            Finish();
        }

        Material Look(Color color, string picture)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (!shader) shader = Shader.Find("Standard");
            if (!shader) return null;
            var material = Own(new Material(shader));
            GLuaBody.Wear(material, color, picture == null ? null : Load(picture, typeof(Texture2D)) as Texture2D);
            return material;
        }

        List<(AssetBundle bundle, GLuaNames names)> Bundles()
        {
            var open = new List<(AssetBundle bundle, GLuaNames names)>();
            if (!addon.FullAccess) return open;
            foreach (var file in files.Where(f => Is(f.Key, ".bundle")))
            {
                if (!bundles.TryGetValue(file.Key, out var had))
                {
                    var bundle = AssetBundle.LoadFromMemory(Bytes(file.Key));
                    if (!bundle) GLua.Print($"[Lua] {addon.FileName}: {file.Value.Name} wont open. its for another unity, or another addon already has the same one.", GConsole.LogLevel.Error);
                    bundles[file.Key] = had = (bundle, new GLuaNames(bundle ? bundle.GetAllAssetNames() : Array.Empty<string>()));
                }
                if (had.bundle) open.Add(had);
            }
            return open;
        }

        internal void CloseBundles()
        {
            foreach (var (bundle, _) in bundles.Values) if (bundle) bundle.Unload(false);
            bundles.Clear();
        }

        internal void Forget()
        {
            CloseBundles();
            foreach (var thing in spawned) if (thing) UnityEngine.Object.Destroy(thing);
            foreach (var thing in owned) if (thing) UnityEngine.Object.Destroy(thing);
            if (cupboard) UnityEngine.Object.Destroy(cupboard.gameObject);
            spawned.Clear();
            owned.Clear();
            loaded.Clear();
        }
    }
}
