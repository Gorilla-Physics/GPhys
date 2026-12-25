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
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using GPhys.Types.Maps.GoldSrc;
using UnityEngine;

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourceContent : IDisposable
    {
        private const int MaxAssetSize = 128 * 1024 * 1024;
        private readonly ZipArchive pak;
        private readonly Dictionary<string, ZipArchiveEntry> packed = new(StringComparer.OrdinalIgnoreCase);
        private readonly List<(string Directory, Vpk Archive)> mounts = new();
        private readonly Dictionary<string, Texture2D> textures = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, bool> alphaTextures = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, Texture2D> dataTextures = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, (byte[] Bytes, int Frames)> animatedTextures = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<(string Path, int Frame), Texture2D> textureFrames = new();
        private readonly Dictionary<string, Texture2D> turnedTextures = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, SurfaceMaterial> materials = new(StringComparer.OrdinalIgnoreCase);
        private readonly Func<Texture, Texture> own;

        internal enum SurfaceBlend { None, Blend, Add, BlendAdd, Modulate, Modulate2x }

        internal readonly struct SurfaceMaterial
        {
            internal readonly Texture2D Texture;
            internal readonly bool Transparent;
            internal readonly bool AlphaTest;
            internal readonly bool Unlit;
            internal readonly bool Water, Additive, Reflective, TwoTextures;
            internal readonly string Shader;
            internal readonly SurfaceBlend Blend;
            internal readonly Texture2D Texture2, Normal, Normal2, EnvMask, BlendMask, Detail;
            internal readonly string Environment;
            internal readonly List<SourceMaterialProxies.Proxy> Proxies;
            private readonly Dictionary<string, string> parameters;

            internal SurfaceMaterial(Texture2D texture, Texture2D texture2, Texture2D normal, Texture2D normal2,
                Texture2D envMask, Texture2D blendMask, Texture2D detail, bool water, bool unlit, bool reflective, bool twoTextures,
                Dictionary<string, string> parameters, string shader, bool textureAlpha, List<SourceMaterialProxies.Proxy> proxies)
            {
                Proxies = proxies;
                Texture = texture;
                Texture2 = texture2;
                Normal = normal;
                Normal2 = normal2;
                EnvMask = envMask;
                BlendMask = blendMask;
                Detail = detail;
                this.parameters = parameters;
                Water = water;
                Unlit = unlit;
                Reflective = reflective;
                TwoTextures = twoTextures;
                Environment = parameters.TryGetValue("$envmap", out var path) && path.Length > 0 ? Normalize(path) :
                    reflective ? "env_cubemap" : null;
                Additive = Flag("$additive");
                Shader = shader.ToLowerInvariant();
                AlphaTest = Flag("$alphatest");
                Blend = PickBlend(Shader, Additive, textureAlpha, parameters);
                Transparent = water || Blend != SurfaceBlend.None;

                bool Flag(string key) => parameters.TryGetValue(key, out var flag) && flag == "1";
            }

            // EvaluateBlendRequirements. a material that only says $translucent stays solid when its texture has no alpha.
            private static SurfaceBlend PickBlend(string shader, bool additive, bool textureAlpha, Dictionary<string, string> values)
            {
                bool Flag(string key) => values.TryGetValue(key, out var flag) && float.TryParse(flag, NumberStyles.Float, CultureInfo.InvariantCulture, out float on) && on != 0f;
                if (shader == "decalmodulate" || shader == "modulate" && Flag("$mod2x")) return SurfaceBlend.Modulate2x;
                if (shader == "modulate") return SurfaceBlend.Modulate;
                if (shader is "volumeclouds" or "refract" or "core" || shader.StartsWith("decalbasetimeslightmapalphablend")) return SurfaceBlend.Blend;
                bool blended = Flag("$vertexalpha") || values.TryGetValue("$alpha", out var text) &&
                    float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float alpha) && alpha < 1f ||
                    textureAlpha && Flag("$translucent") && !Flag("$alphatest") && !Flag("$selfillum") && !Flag("$basealphaenvmapmask");
                return additive ? blended ? SurfaceBlend.BlendAdd : SurfaceBlend.Add : blended ? SurfaceBlend.Blend : SurfaceBlend.None;
            }

            internal bool Enabled(string key) => Number(key, 0) != 0;
            internal string Parameter(string key) => parameters.TryGetValue(key, out var value) ? value : null;
            internal float Number(string key, float fallback) => parameters.TryGetValue(key, out string value) &&
                float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float number) && float.IsFinite(number)
                ? number : fallback;

            internal Vector3 Vector(string key, Vector3 fallback)
            {
                if (!parameters.TryGetValue(key, out var value) ||
                    !TryVector(value.Trim('[', ']', '{', '}', ' '), out var result)) return fallback;
                return value.TrimStart().StartsWith("{", StringComparison.Ordinal) ? result / 255f : result;
            }

            // people type these in as they see them, the lighting maths wants them linear.
            internal Vector3 Color(string key)
            {
                var value = Vector(key, Vector3.one);
                for (int i = 0; i < 3; i++) value[i] = Mathf.Pow(Mathf.Max(0f, value[i]), 2.2f);
                return value;
            }

            internal (Vector4 First, Vector4 Second) Transform(string key) => ParseTransform(Parameter(key));

            internal static (Vector4 First, Vector4 Second) ParseTransform(string transform)
            {
                Vector2 center = Vector2.zero, scale = Vector2.one, translation = Vector2.zero;
                float rotation = 0;
                if (transform != null)
                {
                    var parts = transform.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                    for (int i = 0; i + 1 < parts.Length; i++)
                    {
                        string command = parts[i];
                        float first = Read(parts[++i], 0);
                        if (command.Equals("rotate", StringComparison.OrdinalIgnoreCase)) { rotation = first * Mathf.Deg2Rad; continue; }
                        if (i + 1 == parts.Length) break;
                        var pair = new Vector2(first, Read(parts[++i], 0));
                        if (command.Equals("center", StringComparison.OrdinalIgnoreCase)) center = pair;
                        else if (command.Equals("scale", StringComparison.OrdinalIgnoreCase)) scale = pair;
                        else if (command.Equals("translate", StringComparison.OrdinalIgnoreCase)) translation = pair;
                    }
                }
                float cos = Mathf.Cos(rotation), sin = Mathf.Sin(rotation);
                var u = new Vector2(scale.x * cos, -scale.y * sin);
                var v = new Vector2(scale.x * sin, scale.y * cos);
                return (new Vector4(u.x, u.y, center.x + translation.x - Vector2.Dot(u, center)),
                    new Vector4(v.x, v.y, center.y + translation.y - Vector2.Dot(v, center)));

                static float Read(string value, float fallback) =>
                    float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float number) && float.IsFinite(number) ? number : fallback;
            }
        }

        internal static bool TryVector(string text, out Vector3 value)
        {
            value = default;
            if (string.IsNullOrWhiteSpace(text)) return false;
            var parts = text.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2) return false;
            for (int i = 0; i < Math.Min(parts.Length, 3); i++)
            {
                if (!float.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out float axis) || !float.IsFinite(axis))
                    return false;
                value[i] = axis;
            }
            return true;
        }
        internal int MissingMaterials { get; private set; }
        internal int DecodedTextures => textures.Values.Count(value => value) + dataTextures.Values.Count(value => value);

        internal SourceContent(byte[] zip, IEnumerable<string> roots, Func<Texture, Texture> own)
        {
            this.own = own;
            if (zip.Length > 0)
            {
                // one of valve's own demo maps ships with garbage in here.
                try
                {
                    pak = new ZipArchive(new MemoryStream(zip, false), ZipArchiveMode.Read);
                    foreach (var entry in pak.Entries) packed.TryAdd(Normalize(entry.FullName), entry);
                    IndexCubemaps();
                }
                catch (InvalidDataException error) { Log.Warn($"[Source] This map's packed files are broken, going without them: {error.Message}"); }
            }
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string root in roots)
            {
                if (Directory.Exists(root))
                {
                    mounts.Add((root, null));
                    foreach (string path in Directory.EnumerateFiles(root, "*.vpk").OrderBy(path => path, StringComparer.OrdinalIgnoreCase))
                    {
                        string stem = Path.GetFileNameWithoutExtension(path);
                        if (stem.Length >= 4 && stem[^4] == '_' && ushort.TryParse(stem.Substring(stem.Length - 3), out _)) continue;
                        AddArchive(path);
                    }
                    string custom = Path.Combine(root, "custom");
                    if (Directory.Exists(custom))
                        foreach (string path in Directory.EnumerateFiles(custom, "*.vpk")) AddArchive(path);
                }
                else if (root.EndsWith(".vpk", StringComparison.OrdinalIgnoreCase))
                {
                    string directory = root.Substring(0, root.Length - 4) + "_dir.vpk";
                    AddArchive(File.Exists(directory) ? directory : root);
                }
            }

            void AddArchive(string path)
            {
                if (!File.Exists(path) || !seen.Add(path)) return;
                try { mounts.Add((null, new Vpk(path))); }
                catch (IOException error) { Log.Warn($"[Source] Could not mount {Path.GetFileName(path)}: {error.Message}"); }
            }
        }

        internal byte[] Read(string name)
        {
            name = Normalize(name);
            if (name.Length == 0 || name.Split('/').Any(segment => segment is ".." or "." || segment.Contains(':'))) return null;
            if (packed.TryGetValue(name, out var entry) && entry.Length <= MaxAssetSize)
            {
                using var stream = entry.Open();
                var bytes = new byte[(int)entry.Length];
                Fill(stream, bytes, 0, bytes.Length);
                return bytes;
            }
            foreach (var (root, archive) in mounts)
            {
                if (archive != null)
                {
                    if (archive.Read(name) is byte[] bytes) return bytes;
                    continue;
                }
                string file = Path.Combine(root, name);
                if (File.Exists(file) && new FileInfo(file).Length <= MaxAssetSize) return File.ReadAllBytes(file);
            }
            return null;
        }

        internal SurfaceMaterial Material(string name)
        {
            if (materials.TryGetValue(name, out var found)) return found;
            var proxies = new List<SourceMaterialProxies.Proxy>();
            var parameters = ReadMaterial("materials/" + Normalize(name) + ".vmt", 0, out string shader, proxies);
            bool core = shader.Equals("core", StringComparison.OrdinalIgnoreCase);
            bool water = shader.Equals("water", StringComparison.OrdinalIgnoreCase);
            bool reflective = shader.Equals("lightmappedreflective", StringComparison.OrdinalIgnoreCase);
            bool fracturedGlass = shader.Equals("shatteredglass", StringComparison.OrdinalIgnoreCase);
            Texture2D texture = fracturedGlass ? Load("$detail") : Load("$basetexture");
            if (texture && parameters.TryGetValue("$frame", out var value) && int.TryParse(value, out int frame) && frame != 0)
                texture = TextureFrame(texture.name, frame, false) ?? texture;
            if (!texture && fracturedGlass) texture = Load("$basetexture");
            if (!texture && reflective) texture = Load("%tooltexture");
            if (!texture && shader.Equals("refract", StringComparison.OrdinalIgnoreCase)) texture = Load("$refracttinttexture");
            bool textureless = water || core || shader.ToLowerInvariant() is "refract" or "windowimposter" ||
                parameters.TryGetValue("$basetexture", out string live) && live.TrimStart('_').StartsWith("rt_", StringComparison.OrdinalIgnoreCase);
            if (!texture && !textureless) texture = Texture(name);
            if (!texture && !textureless) MissingMaterials++;
            Texture2D normal = Load("$bumpmap", true);
            if (water || !normal) normal = Load("$normalmap", true) ?? normal;
            bool terrain = shader.Equals("worldvertextransition", StringComparison.OrdinalIgnoreCase);
            bool twoTextures = shader.Equals("unlittwotexture", StringComparison.OrdinalIgnoreCase);
            bool clouds = shader.Equals("volumeclouds", StringComparison.OrdinalIgnoreCase);
            bool unlit = twoTextures || clouds || core || shader.ToLowerInvariant() is "unlitgeneric" or "sprite" or "modulate" or "decalmodulate" or
                "refract" or "windowimposter" or "monitorscreen";
            found = new SurfaceMaterial(texture, terrain || clouds ? Load("$basetexture2") : twoTextures ? Load("$texture2") : core ? Load("$flowmap", true) : null, normal,
                terrain ? Load("$bumpmap2", true) : null, Load("$envmapmask", true),
                terrain ? Load("$blendmodulatetexture", true) : clouds ? Load("$basetexture3") : core ? Load("$corecolortexture", true) : null, fracturedGlass ? null : Load("$detail", true), water,
                unlit, reflective, twoTextures, parameters, shader, parameters.ContainsKey("$translucent") && HasAlpha(texture), proxies);
            materials.Add(name, found);
            return found;

            Texture2D Load(string key, bool linear = false) =>
                parameters.TryGetValue(key, out string path) && path.Length > 0 ? Texture(path, linear) : null;
        }

        private Dictionary<string, string> ReadMaterial(string file, int depth, out string shader, List<SourceMaterialProxies.Proxy> proxies = null)
        {
            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            shader = string.Empty;
            if (depth >= 6 || Read(file) is not byte[] bytes) return result;
            var tokens = MapKeyValues.Tokenize(Encoding.UTF8.GetString(bytes).TrimStart('\uFEFF'));
            if (tokens.Count < 3) return result;
            shader = tokens[0];
            if (shader.Equals("patch", StringComparison.OrdinalIgnoreCase))
            {
                int include = tokens.FindIndex(token => token.Equals("include", StringComparison.OrdinalIgnoreCase));
                if (include >= 0 && include + 1 < tokens.Count)
                    result = ReadMaterial(tokens[include + 1], depth + 1, out shader, proxies);
            }
            int patchDepth = 1;
            var blocks = new Stack<string>();
            for (int i = 2; i + 1 < tokens.Count; i++)
            {
                if (tokens[i] == "}") { if (blocks.Count > 0) blocks.Pop(); continue; }
                if (tokens[i + 1] == "{")
                {
                    blocks.Push(tokens[i++].ToLowerInvariant());
                    if (blocks.Count == 2 && blocks.ToArray()[1] == "proxies") proxies?.Add(new SourceMaterialProxies.Proxy(blocks.Peek()));
                    continue;
                }
                string block = blocks.Count > 0 ? blocks.ToArray()[^1] : "";
                string name = Condition(tokens[i]);
                if (name == null || !Applies(block)) { i++; continue; }
                // proxies name materials vars as values. reading those as settings used to turn "$alpha" into the word "resultvar".
                if (block == "proxies")
                {
                    if (blocks.Count == 2 && proxies?.Count > 0) proxies[^1].Args[name] = tokens[i + 1];
                    if (name.ToLowerInvariant() is "texturescrollvar" or "texturescrollrate" or "texturescrollangle" or "toggleshouldwrap")
                        result[name] = tokens[i + 1];
                    else if (blocks.Peek() == "sine" && name.Equals("resultvar", StringComparison.OrdinalIgnoreCase))
                        AverageSine(tokens, i, result);
                    i++;
                    continue;
                }
                if (blocks.Count <= patchDepth && (name.StartsWith("$") || tokens[i].Equals("%tooltexture", StringComparison.OrdinalIgnoreCase) ||
                    name.Equals("toggleShouldWrap", StringComparison.OrdinalIgnoreCase)))
                    result[name] = tokens[i + 1];
                i++;
            }
            return result;

            static bool Applies(string block) => block is "" or "proxies" or "insert" or "replace" || block.EndsWith("_dx9") || block.EndsWith("_hdr") ||
                block.Contains("dx90") && !block.StartsWith("<");

            static string Condition(string key)
            {
                int mark = key.IndexOf('?');
                if (mark < 0) return key;
                return key.Substring(0, mark).ToLowerInvariant() is "srgb" or "hdr" or "!360" or "!ldr" or "!lowfill" ? key.Substring(mark + 1) : null;
            }
        }

        // the flicker is too quick to matter. the middle of it isn't.
        private static void AverageSine(List<string> tokens, int at, Dictionary<string, string> result)
        {
            int start = at, end = at;
            while (tokens[start - 1] != "{") start--;
            while (end < tokens.Count && tokens[end] != "}") end++;
            float low = 0f, high = 1f;
            // some of them borrow their limits from other variables. those can keep whatever the material said.
            for (int i = start; i + 1 < end; i += 2)
            {
                if (!float.TryParse(tokens[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out float value))
                {
                    if (tokens[i].StartsWith("sinem", StringComparison.OrdinalIgnoreCase)) return;
                    continue;
                }
                if (tokens[i].Equals("sinemin", StringComparison.OrdinalIgnoreCase)) low = value;
                else if (tokens[i].Equals("sinemax", StringComparison.OrdinalIgnoreCase)) high = value;
            }
            result[tokens[at + 1]] = ((low + high) * .5f).ToString(CultureInfo.InvariantCulture);
        }

        private bool HasAlpha(Texture2D texture)
        {
            const int oneBit = 0x1000, eightBit = 0x2000;
            if (!texture) return false;
            if (!alphaTextures.TryGetValue(texture.name, out bool alpha))
                alphaTextures[texture.name] = alpha = Read(texture.name) is byte[] data && ReadVtf(data, out var vtf) && (vtf.Flags & (oneBit | eightBit)) != 0;
            return alpha;
        }

        internal Dictionary<string, string> RawMaterial(string name, out string shader, List<SourceMaterialProxies.Proxy> proxies = null) =>
            ReadMaterial("materials/" + Normalize(name) + ".vmt", 0, out shader, proxies);

        // every frame of an animated .vtf, or nothing if it only has the one.
        internal Texture2D[] Frames(string path)
        {
            path = TexturePath(path);
            int count = FrameCount(path);
            if (count <= 1) return null;
            var frames = new Texture2D[count];
            for (int i = 0; i < count; i++) frames[i] = TextureFrame(path, i, true);
            return frames;
        }

        // VTF_RSRC_SHEET. only 7.3 and up can carry one.
        internal SourceSheet Sheet(string path)
        {
            if (Read(TexturePath(path)) is not byte[] data || data.Length < 80 || BitConverter.ToInt32(data, 8) < 3) return null;
            int count = Math.Min(BitConverter.ToInt32(data, 68), (data.Length - 80) / 8);
            for (int i = 0; i < count; i++)
            {
                if ((BitConverter.ToUInt32(data, 80 + i * 8) & 0xffffff) != 0x10) continue;
                int at = BitConverter.ToInt32(data, 84 + i * 8);
                if (at < 0 || at > data.Length - 4) return null;
                int size = BitConverter.ToInt32(data, at);
                if (size <= 0 || size > data.Length - at - 4) return null;
                try { return new SourceSheet(data.AsSpan(at + 4, size).ToArray()); }
                catch (IOException error)
                {
                    Log.Warn($"[Source] {path} has a broken sprite sheet: {error.Message}");
                    return null;
                }
            }
            return null;
        }

        // $extractgreenalpha keeps one grey picture in green and the next in alpha. unpack them on top of each other.
        internal Texture2D PackedParticle(string path, string ramp)
        {
            string name = TexturePath(path) + "|" + ramp;
            if (textures.TryGetValue(name, out var texture)) return texture;
            textures[name] = null;
            if (Read(TexturePath(path)) is not byte[] data || !ReadVtf(data, out var vtf) || vtf.Faces != 1 || vtf.Format is 24 or 25) return null;
            int size = Size(vtf.Format, vtf.Width, vtf.Height), first = data.Length - size;
            if (first < vtf.Offset) return null;
            var pixels = DecodePixels(data, first, vtf.Width, vtf.Height, vtf.Format);
            Color32[] colors = null;
            Vtf slope = default;
            if (!string.IsNullOrEmpty(ramp) && Read(TexturePath(ramp)) is byte[] rampData && ReadVtf(rampData, out slope) && slope.Faces == 1 && slope.Format is not (24 or 25))
                colors = DecodePixels(rampData, rampData.Length - Size(slope.Format, slope.Width, slope.Height), slope.Width, slope.Height, slope.Format);
            int step = Math.Max(vtf.Width, vtf.Height) > 1024 ? 2 : 1, width = vtf.Width / step, height = vtf.Height / step;
            var stacked = new Color32[width * height * 2];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    var pixel = pixels[y * step * vtf.Width + x * step];
                    stacked[y * width + x] = Grey(pixel.g);
                    stacked[(y + height) * width + x] = Grey(pixel.a);
                }
            texture = new Texture2D(width, height * 2, TextureFormat.RGBA32, true, false) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            texture.SetPixels32(stacked);
            texture.Apply(true, true);
            own(texture);
            return textures[name] = texture;

            Color32 Grey(byte value)
            {
                if (colors == null) return new Color32(value, value, value, value);
                var color = colors[value * (slope.Height - 1) / 255 * slope.Width + value * (slope.Width - 1) / 255];
                color.a = value;
                return color;
            }
        }

        private static string TexturePath(string path)
        {
            path = Normalize(path);
            if (!path.StartsWith("materials/", StringComparison.OrdinalIgnoreCase)) path = "materials/" + path;
            if (!path.EndsWith(".vtf", StringComparison.OrdinalIgnoreCase)) path += ".vtf";
            return path;
        }

        internal (Texture2D Texture, Vector4 U, Vector4 V) SkyFace(string name, bool hdr)
        {
            var parameters = ReadMaterial("materials/" + name + ".vmt", 0, out _);
            parameters.TryGetValue("$basetexturetransform", out var transform);
            var (u, v) = SurfaceMaterial.ParseTransform(transform);
            if (hdr)
            {
                if (parameters.TryGetValue("$hdrbasetexture", out var hdrPath) && Texture(hdrPath) is { } floatSky)
                    return (floatSky, u, v);
                if (parameters.TryGetValue("$hdrcompressedtexture", out var path) &&
                    Read(TexturePath(path)) is byte[] bytes && DecodeVtf(bytes, true, true) is { } decoded)
                {
                    decoded.name = path;
                    own(decoded);
                    return (decoded, u, v);
                }
            }
            var texture = parameters.TryGetValue("$basetexture", out var basePath) && Texture(basePath) is { } ldr ? ldr : Texture(name);
            return (texture, u, v);
        }

        internal Texture2D Texture(string path, bool linear = false)
        {
            path = TexturePath(path);
            var cache = linear ? dataTextures : textures;
            if (cache.TryGetValue(path, out var texture)) return texture;
            try
            {
                if (Read(path) is byte[] bytes)
                {
                    texture = DecodeVtf(bytes, linear);
                    if (texture)
                    {
                        texture.name = path;
                        own(texture);
                    }
                }
            }
            catch (IOException swallowed) { Log.Chatty($"SourceContent.Texture shrugged off {swallowed.GetType().Name}: {swallowed.Message}"); }
            cache[path] = texture;
            return texture;
        }

        // the same picture with its sides swapped, for things drawn with a LineRenderer.
        internal Texture2D Lengthwise(string path)
        {
            if (turnedTextures.TryGetValue(path, out var turned)) return turned;
            var source = Read(path) is byte[] bytes ? DecodeVtf(bytes, false, keepReadable: true) : null;
            if (source)
            {
                int width = source.width, height = source.height;
                var before = source.GetPixels32();
                var after = new Color32[before.Length];
                for (int y = 0; y < height; y++)
                    for (int x = 0; x < width; x++) after[x * height + y] = before[y * width + x];
                turned = new Texture2D(height, width, TextureFormat.RGBA32, true)
                {
                    name = path, filterMode = source.filterMode, wrapModeU = source.wrapModeV, wrapModeV = source.wrapModeU
                };
                turned.SetPixels32(after);
                turned.Apply(true, true);
                own(turned);
                UnityEngine.Object.DestroyImmediate(source);
            }
            turnedTextures.Add(path, turned);
            return turned;
        }

        internal int FrameCount(string path)
        {
            if (!animatedTextures.TryGetValue(path, out var source))
            {
                byte[] bytes = Read(path);
                source = bytes != null && ReadVtf(bytes, out var header) && header.Frames > 1
                    ? (bytes, header.Frames) : default;
                animatedTextures.Add(path, source);
            }
            return Math.Max(1, source.Frames);
        }

        internal Texture2D TextureFrame(string path, int frame, bool wrap, bool linear = false)
        {
            if (FrameCount(path) <= 1) return null;
            var source = animatedTextures[path];
            frame = wrap ? (frame % source.Frames + source.Frames) % source.Frames : Math.Clamp(frame, 0, source.Frames - 1);
            if (frame == 0) return Texture(path, linear);
            if (textureFrames.TryGetValue((path, linear ? -frame : frame), out var texture)) return texture;
            texture = DecodeVtf(source.Bytes, linear, frame: frame);
            if (texture)
            {
                texture.name = path;
                own(texture);
            }
            textureFrames.Add((path, linear ? -frame : frame), texture);
            return texture;
        }

        private readonly struct Vtf
        {
            internal readonly int Width, Height, Depth, Flags, Frames, Faces, Format, Mipmaps, Offset;

            internal Vtf(int width, int height, int depth, int flags, int frames, int faces, int format, int mipmaps, int offset)
            {
                Width = width;
                Height = height;
                Depth = depth;
                Flags = flags;
                Frames = frames;
                Faces = faces;
                Format = format;
                Mipmaps = mipmaps;
                Offset = offset;
            }
        }

        private static bool ReadVtf(byte[] data, out Vtf vtf)
        {
            vtf = default;
            if (data.Length < 64 || BitConverter.ToUInt32(data, 0) != 0x00465456 ||
                BitConverter.ToInt32(data, 4) != 7) return false;
            int minor = BitConverter.ToInt32(data, 8);
            int header = BitConverter.ToInt32(data, 12);
            int width = BitConverter.ToUInt16(data, 16), height = BitConverter.ToUInt16(data, 18);
            if (width == 0 || height == 0 || width > 8192 || height > 8192 ||
                header < (minor >= 2 ? 65 : 64) || header > data.Length) return false;
            int flags = BitConverter.ToInt32(data, 20), frames = Math.Max(1, (int)BitConverter.ToUInt16(data, 24));
            int faces = (flags & 0x4000) == 0 ? 1 : minor < 5 && BitConverter.ToUInt16(data, 26) != 0xffff ? 7 : 6;
            int format = BitConverter.ToInt32(data, 52), mipmaps = data[56];
            int lowFormat = BitConverter.ToInt32(data, 57);
            int offset = header + Size(lowFormat, data[61], data[62]);
            if (minor >= 3 && header >= 80)
            {
                int count = BitConverter.ToInt32(data, 68);
                for (int i = 0; i < count && i < (header - 80) / 8; i++)
                    if ((BitConverter.ToUInt32(data, 80 + i * 8) & 0xffffff) == 0x30)
                    {
                        offset = BitConverter.ToInt32(data, 84 + i * 8);
                        break;
                    }
            }
            if (mipmaps < 1 || mipmaps > 16 || Size(format, width, height) == 0) return false;
            int depth = minor >= 2 ? Math.Max(1, (int)BitConverter.ToUInt16(data, 63)) : 1;
            vtf = new Vtf(width, height, depth, flags, frames, faces, format, mipmaps, offset);
            return true;
        }

        private static Texture2D DecodeVtf(byte[] data, bool linear, bool scaledSky = false, int frame = 0, bool keepReadable = false)
        {
            if (!ReadVtf(data, out var vtf) || vtf.Faces != 1 || (uint)frame >= vtf.Frames) return null;
            int width = vtf.Width, height = vtf.Height, format = vtf.Format, mipmaps = vtf.Mipmaps;
            int depth = vtf.Depth, offset = vtf.Offset;
            long start = offset;
            for (int mip = mipmaps - 1; mip > 0; mip--)
                start += (long)Size(format, Math.Max(1, width >> mip), Math.Max(1, height >> mip)) * vtf.Frames * Math.Max(1, depth >> mip);
            int size = Size(format, width, height);
            start += (long)size * frame * depth;
            if (start < 0 || start > data.Length - size) return null;
            int first = (int)start;
            if (scaledSky || format is 24 or 25)
            {
                var hdr = new Texture2D(width, height, TextureFormat.RGBAHalf, true, true);
                SetSampling(hdr, vtf.Flags);
                var pixels = new Color[width * height];
                if (format is 24 or 25)
                    for (int i = 0; i < pixels.Length; i++)
                    {
                        int at = first + i * 8;
                        pixels[i] = new Color(HdrChannel(data, at, format), HdrChannel(data, at + 2, format),
                            HdrChannel(data, at + 4, format), 1);
                    }
                else
                {
                    var scaled = DecodePixels(data, first, width, height, format);
                    for (int i = 0; i < scaled.Length; i++)
                    {
                        Color color = scaled[i];
                        pixels[i] = new Color(color.r * color.a * 8, color.g * color.a * 8, color.b * color.a * 8, 1);
                    }
                }
                hdr.SetPixels(pixels);
                hdr.Apply(true, !keepReadable);
                return hdr;
            }
            if (format is 13 or 15 or 20 && width % 4 == 0 && height % 4 == 0)
            {
                TextureFormat unityFormat = format == 15 ? TextureFormat.DXT5 : TextureFormat.DXT1;
                int bytes = 0;
                for (int mip = 0; mip < mipmaps; mip++) bytes += Size(format, Math.Max(1, width >> mip), Math.Max(1, height >> mip));
                var raw = new byte[bytes];
                long source = offset;
                int target = bytes;
                for (int mip = mipmaps - 1; mip >= 0; mip--)
                {
                    int part = Size(format, Math.Max(1, width >> mip), Math.Max(1, height >> mip));
                    long image = source + (long)part * frame * Math.Max(1, depth >> mip);
                    if (image < 0 || image > data.Length - part) return null;
                    target -= part;
                    Buffer.BlockCopy(data, (int)image, raw, target, part);
                    source += (long)part * vtf.Frames * Math.Max(1, depth >> mip);
                }
                var compressed = new Texture2D(width, height, unityFormat, mipmaps, linear);
                SetSampling(compressed, vtf.Flags);
                compressed.LoadRawTextureData(raw);
                compressed.Apply(false, !keepReadable);
                return compressed;
            }
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, true, linear);
            SetSampling(texture, vtf.Flags);
            texture.SetPixels32(DecodePixels(data, first, width, height, format));
            texture.Apply(true, !keepReadable);
            return texture;
        }

        private static float HdrChannel(byte[] data, int offset, int format)
        {
            ushort bits = BitConverter.ToUInt16(data, offset);
            float value = format == 24 ? Mathf.HalfToFloat(bits) : bits * (16f / ushort.MaxValue);
            return float.IsFinite(value) ? Mathf.Max(0, value) : 0;
        }

        private static Color32[] DecodePixels(byte[] data, int first, int width, int height, int format)
        {
            var pixels = new Color32[width * height];
            if (format is 13 or 14 or 15 or 20) DecodeBlocks(data, first, width, height, format, pixels);
            else
            {
                int bytes = Size(format, width, height) / pixels.Length;
                for (int i = 0; i < pixels.Length; i++)
                {
                    int p = first + i * bytes;
                    pixels[i] = format switch
                    {
                        0 => new Color32(data[p], data[p + 1], data[p + 2], data[p + 3]),
                        1 => new Color32(data[p + 3], data[p + 2], data[p + 1], data[p]),
                        2 => new Color32(data[p], data[p + 1], data[p + 2], 255),
                        3 => new Color32(data[p + 2], data[p + 1], data[p], 255),
                        4 => Rgb565(BitConverter.ToUInt16(data, p)),
                        5 => new Color32(data[p], data[p], data[p], 255),
                        6 => new Color32(data[p], data[p], data[p], data[p + 1]),
                        8 => new Color32(255, 255, 255, data[p]),
                        11 => new Color32(data[p + 1], data[p + 2], data[p + 3], data[p]),
                        12 => new Color32(data[p + 2], data[p + 1], data[p], data[p + 3]),
                        16 => new Color32(data[p + 2], data[p + 1], data[p], 255),
                        _ => new Color32(128, 128, 128, 255)
                    };
                }
            }
            return pixels;
        }

        private static void SetSampling(Texture2D texture, int flags)
        {
            texture.wrapModeU = (flags & 4) != 0 ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            texture.wrapModeV = (flags & 8) != 0 ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            texture.filterMode = FilterMode.Trilinear;
        }

        private static int Size(int format, int width, int height)
        {
            if (width <= 0 || height <= 0) return 0;
            return format switch
            {
                13 or 20 => ((width + 3) / 4) * ((height + 3) / 4) * 8,
                14 or 15 => ((width + 3) / 4) * ((height + 3) / 4) * 16,
                24 or 25 => width * height * 8,
                0 or 1 or 11 or 12 or 16 => width * height * 4,
                2 or 3 => width * height * 3,
                4 or 6 => width * height * 2,
                5 or 8 => width * height,
                _ => 0
            };
        }

        private static Color32 Rgb565(ushort bits) => new((byte)(((bits >> 11) & 31) * 255 / 31),
            (byte)(((bits >> 5) & 63) * 255 / 63), (byte)((bits & 31) * 255 / 31), 255);

        private static void DecodeBlocks(byte[] data, int offset, int width, int height, int format, Color32[] pixels)
        {
            var palette = new Color32[4];
            var alpha = new byte[8];
            bool longBlock = format is 14 or 15;
            for (int y = 0; y < height; y += 4)
                for (int x = 0; x < width; x += 4, offset += longBlock ? 16 : 8)
                {
                    int colors = offset + (longBlock ? 8 : 0);
                    ushort a = BitConverter.ToUInt16(data, colors), b = BitConverter.ToUInt16(data, colors + 2);
                    palette[0] = Rgb565(a);
                    palette[1] = Rgb565(b);
                    bool transparent = a <= b && !longBlock;
                    palette[2] = Color32.Lerp(palette[0], palette[1], transparent ? .5f : 1f / 3);
                    palette[3] = transparent ? new Color32(0, 0, 0, 0) : Color32.Lerp(palette[0], palette[1], 2f / 3);
                    uint indices = BitConverter.ToUInt32(data, colors + 4);
                    ulong alphas = longBlock ? BitConverter.ToUInt64(data, offset) : 0UL;
                    if (format == 15)
                    {
                        int hi = alpha[0] = data[offset], lo = alpha[1] = data[offset + 1];
                        int end = hi > lo ? 8 : 6;
                        for (int i = 2; i < end; i++)
                            alpha[i] = (byte)(((end - i) * hi + (i - 1) * lo) / (end - 1));
                        if (end == 6) { alpha[6] = 0; alpha[7] = 255; }
                        alphas >>= 16;
                    }
                    for (int j = 0; j < 16; j++)
                    {
                        int px = x + j % 4, py = y + j / 4;
                        if (px >= width || py >= height) continue;
                        var color = palette[(indices >> (j * 2)) & 3];
                        if (format == 14) color.a = (byte)(((alphas >> (j * 4)) & 15) * 17);
                        if (format == 15) color.a = alpha[(alphas >> (j * 3)) & 7];
                        pixels[py * width + px] = color;
                    }
                }
        }

        internal static string Normalize(string path)
        {
            path = path.Replace('\\', '/').ToLowerInvariant();
            // episode two spells fourteen of its fences "./models/...", and windows let them get away with it.
            while (path.StartsWith("./", StringComparison.Ordinal) || path.StartsWith('/')) path = path.Substring(path[0] == '/' ? 1 : 2);
            return path;
        }

        private static void Fill(Stream stream, byte[] bytes, int start, int length)
        {
            while (length > 0)
            {
                int count = stream.Read(bytes, start, length);
                if (count == 0) throw new EndOfStreamException();
                start += count;
                length -= count;
            }
        }

        public void Dispose() => pak?.Dispose();

        internal sealed class Vpk
        {
            private readonly string path;
            private readonly long embedded;
            private readonly Dictionary<string, Entry> entries = new(StringComparer.OrdinalIgnoreCase);
            internal IEnumerable<string> Names => entries.Keys;
            private readonly struct Entry
            {
                internal readonly ushort Archive;
                internal readonly uint Offset;
                internal readonly uint Length;
                internal readonly byte[] Preload;

                internal Entry(ushort archive, uint offset, uint length, byte[] preload)
                {
                    Archive = archive;
                    Offset = offset;
                    Length = length;
                    Preload = preload;
                }
            }

            internal Vpk(string path)
            {
                this.path = path;
                using var read = new BinaryReader(File.OpenRead(path));
                if (read.ReadUInt32() != 0x55aa1234) throw new InvalidDataException("Invalid VPK signature.");
                int version = read.ReadInt32();
                uint length = read.ReadUInt32();
                int header = version == 1 ? 12 : version == 2 ? 28 : throw new InvalidDataException($"Unsupported VPK version {version}.");
                embedded = header + (long)length;
                if (embedded > read.BaseStream.Length) throw new InvalidDataException("VPK directory exceeds file.");
                read.BaseStream.Position = header;
                while (ReadName() is string extension && extension.Length > 0)
                    while (ReadName() is string folder && folder.Length > 0)
                        while (ReadName() is string name && name.Length > 0)
                        {
                            read.ReadUInt32();
                            ushort preload = read.ReadUInt16(), archive = read.ReadUInt16();
                            uint offset = read.ReadUInt32(), size = read.ReadUInt32();
                            if (read.ReadUInt16() != 0xffff || read.BaseStream.Position + preload > embedded)
                                throw new InvalidDataException("Invalid VPK entry.");
                            string file = (folder == " " ? "" : folder + "/") + name + (extension == " " ? "" : "." + extension);
                            entries.TryAdd(file, new Entry(archive, offset, size, read.ReadBytes(preload)));
                        }

                string ReadName()
                {
                    var buffer = new List<byte>();
                    while (read.BaseStream.Position < embedded)
                    {
                        byte value = read.ReadByte();
                        if (value == 0) return Encoding.UTF8.GetString(buffer.ToArray());
                        buffer.Add(value);
                    }
                    throw new InvalidDataException("Unterminated VPK tree.");
                }
            }

            private string ArchivePath(ushort index) => index == 0x7fff ? path :
                path.EndsWith("_dir.vpk", StringComparison.OrdinalIgnoreCase) ?
                    path.Substring(0, path.Length - 8) + $"_{index:D3}.vpk" : null;

            internal bool Contains(string name) => entries.TryGetValue(name, out var entry) &&
                (entry.Length == 0 ? File.Exists(path) : File.Exists(ArchivePath(entry.Archive)));

            internal byte[] Read(string name, int maxBytes = MaxAssetSize, bool prefixOnly = false)
            {
                if (!entries.TryGetValue(name, out var entry)) return null;
                long length = entry.Preload.Length + (long)entry.Length;
                if (length > maxBytes && !prefixOnly) return null;
                int count = (int)Math.Min(length, maxBytes);
                if (count <= entry.Preload.Length)
                    return count == entry.Preload.Length ? entry.Preload : entry.Preload.AsSpan(0, count).ToArray();
                string archive = ArchivePath(entry.Archive);
                if (archive == null || !File.Exists(archive)) return null;
                using var stream = File.OpenRead(archive);
                long start = (entry.Archive == 0x7fff ? embedded : 0) + entry.Offset;
                if (start > stream.Length - entry.Length) return null;
                stream.Position = start;
                var bytes = new byte[count];
                entry.Preload.CopyTo(bytes, 0);
                Fill(stream, bytes, entry.Preload.Length, count - entry.Preload.Length);
                return bytes;
            }
        }
    }
}
