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
using System.Globalization;
using System.IO;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine.Experimental.Rendering;
using System.Threading.Tasks;
using UnityEngine;

namespace GPhys.Types.Maps
{
    internal static class CubemapCache
    {
        internal static string InstalledSteamBuild(string dataPath)
        {
            var game = Directory.GetParent(dataPath);
            var common = game?.Parent;
            if (common?.Parent == null || !string.Equals(common.Name, "common", StringComparison.OrdinalIgnoreCase))
                return null;

            try
            {
                string manifest = File.ReadAllText(Path.Combine(common.Parent.FullName, "appmanifest_1533390.acf"));
                var installDir = Regex.Match(manifest, @"(?m)^[ \t]*""installdir""[ \t]+""([^""]+)""");
                var build = Regex.Match(manifest, @"(?m)^[ \t]*""buildid""[ \t]+""([0-9]+)""");
                if (string.Equals(installDir.Groups[1].Value, game.Name, StringComparison.OrdinalIgnoreCase) &&
                    ulong.TryParse(build.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out ulong id) && id > 0)
                    return id.ToString(CultureInfo.InvariantCulture);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return null;
        }

        internal static string CacheKey(string map, ulong mapRevision, string gameBuild, int timeOfDay,
            ColorSpace colorSpace, bool hdr) =>
            FormattableString.Invariant($"v3|{gameBuild}|{timeOfDay}|{colorSpace}|{hdr}|{mapRevision:X16}|{map}");

        internal static string DirectoryFor(string map, ulong mapRevision, string gameBuild, int timeOfDay, bool hdr)
        {
            string key = CacheKey(map, mapRevision, gameBuild, timeOfDay, QualitySettings.activeColorSpace, hdr);
            return Path.Combine(Application.persistentDataPath, "GPhys", "Cubemaps", Hash128.Compute(key).ToString());
        }

        internal static string FileFor(string directory, Vector3 p, int size)
        {
            string key = $"{BitConverter.SingleToInt32Bits(p.x):X8}{BitConverter.SingleToInt32Bits(p.y):X8}{BitConverter.SingleToInt32Bits(p.z):X8}";
            return Path.Combine(directory, $"{size}_{key}.cube");
        }

        internal static int ByteCount(int size, int bytesPerPixel)
        {
            int bytes = 0;
            for (int side = size; side > 0; side >>= 1) bytes += 6 * side * side * bytesPerPixel;
            return bytes;
        }

        internal static Task<byte[]> Read(string file, int minLength, int maxLength) => Task.Run(() =>
        {
            var info = new FileInfo(file);
            return info.Exists && info.Length >= minLength && info.Length <= maxLength ? File.ReadAllBytes(file) : null;
        });

        internal const int SiteBytes = 9 * sizeof(float);

        internal static byte[] EncodeLayout(List<CubemapLayout.Site> sites)
        {
            using var stream = new MemoryStream(sites.Count * SiteBytes);
            using var writer = new BinaryWriter(stream);
            foreach (var site in sites)
            {
                WriteVector(writer, site.Position);
                WriteVector(writer, site.Influence.center);
                WriteVector(writer, site.Influence.size);
            }
            return stream.ToArray();
        }

        private static void WriteVector(BinaryWriter writer, Vector3 value)
        {
            writer.Write(value.x);
            writer.Write(value.y);
            writer.Write(value.z);
        }

        private static Vector3 ReadVector(BinaryReader reader) =>
            new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());

        private static bool Finite(Vector3 v) => float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);

        internal static List<CubemapLayout.Site> DecodeLayout(byte[] bytes)
        {
            if (bytes == null || bytes.Length % SiteBytes != 0) return null;
            int count = bytes.Length / SiteBytes;
            if (count < CubemapLayout.Minimum || count > CubemapLayout.Maximum) return null;
            var sites = new List<CubemapLayout.Site>(count);
            using var reader = new BinaryReader(new MemoryStream(bytes));
            for (int i = 0; i < count; i++)
            {
                Vector3 point = ReadVector(reader), center = ReadVector(reader), size = ReadVector(reader);
                var bounds = new Bounds(center, size);
                if (!Finite(point) || !Finite(center) || !Finite(size) ||
                    size.x <= 0 || size.y <= 0 || size.z <= 0 || !bounds.Contains(point)) return null;
                sites.Add(new CubemapLayout.Site { Position = point, Influence = bounds });
            }
            return sites;
        }

        internal static Task Write(string file, byte[] data) => Task.Run(() =>
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            string temp = Path.Combine(Path.GetDirectoryName(file), Path.GetRandomFileName());
            try
            {
                File.WriteAllBytes(temp, data);
                if (!File.Exists(file))
                {
                    try
                    {
                        File.Move(temp, file);
                        return;
                    }
                    catch (IOException) when (File.Exists(file)) { }
                }
                File.Replace(temp, file, null);
            }
            finally
            {
                if (File.Exists(temp)) File.Delete(temp);
            }
        });

        internal static GraphicsFormat PixelFormat(bool hdr) =>
            hdr ? GraphicsFormat.R16G16B16A16_SFloat : GraphicsFormat.R8G8B8A8_UNorm;

        internal static Cubemap Upload(byte[] data, int size, bool hdr)
        {
            var cube = new Cubemap(size, PixelFormat(hdr), TextureCreationFlags.MipChain) { filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp };
            int offset = 0;
            for (int mip = 0; mip < cube.mipmapCount; mip++)
            {
                int side = Mathf.Max(1, size >> mip);
                int length = side * side * (hdr ? 8 : 4);
                for (int f = 0; f < 6; f++)
                {
                    cube.SetPixelData(data, mip, (CubemapFace)f, offset);
                    offset += length;
                }
            }
            cube.Apply(false, true);
            return cube;
        }
    }
}
