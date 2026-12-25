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
using UnityEngine;

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourceContent
    {
        private readonly Dictionary<string, Cubemap> cubemaps = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<Vector3Int, (string Ldr, string Hdr)> probes = new();
        private string defaultLdr, defaultHdr;
        internal bool HasMapCubemaps => probes.Count > 0 || defaultLdr != null || defaultHdr != null;
        internal int DecodedCubemaps { get; private set; }

        private void IndexCubemaps()
        {
            foreach (string path in packed.Keys)
            {
                if (!path.StartsWith("materials/maps/", StringComparison.Ordinal) || !path.EndsWith(".vtf", StringComparison.Ordinal))
                    continue;
                bool hdr = path.EndsWith(".hdr.vtf", StringComparison.Ordinal);
                string name = path.Substring(path.LastIndexOf('/') + 1);
                name = name.Substring(0, name.Length - (hdr ? 8 : 4));
                if (name == "cubemapdefault")
                {
                    if (hdr) defaultHdr = path;
                    else defaultLdr = path;
                    continue;
                }
                var position = name.Split('_');
                if (position.Length != 3 || !position[0].StartsWith("c", StringComparison.Ordinal) ||
                    !int.TryParse(position[0].Substring(1), out int x) || !int.TryParse(position[1], out int y) ||
                    !int.TryParse(position[2], out int z)) continue;
                var point = new Vector3Int(x, y, z);
                probes.TryGetValue(point, out var pair);
                probes[point] = hdr ? (pair.Ldr, path) : (path, pair.Hdr);
            }
        }

        internal string SelectCubemap(string name, Vector3Int[] samples, Vector3 origin, bool hdr)
        {
            if (name != null && name != "env_cubemap")
            {
                string path = TexturePath(name);
                if (path.EndsWith(".hdr.vtf", StringComparison.Ordinal))
                {
                    string ldrPath = path.Substring(0, path.Length - 8) + ".vtf";
                    return !hdr && packed.ContainsKey(ldrPath) ? ldrPath : path;
                }
                string hdrPath = path.Substring(0, path.Length - 4) + ".hdr.vtf";
                if (hdr && packed.ContainsKey(hdrPath)) return hdrPath;
                return path;
            }
            float closest = float.PositiveInfinity;
            string result = null;
            foreach (var sample in samples)
            {
                if (!probes.TryGetValue(sample, out var pair)) continue;
                float distance = (origin - (Vector3)sample).sqrMagnitude;
                if (distance >= closest) continue;
                closest = distance;
                result = hdr ? pair.Hdr ?? pair.Ldr : pair.Ldr ?? pair.Hdr;
            }
            return result ?? (hdr ? defaultHdr ?? defaultLdr : defaultLdr ?? defaultHdr);
        }

        private readonly Dictionary<string, Cubemap> reflectionCubes = new(StringComparer.OrdinalIgnoreCase);

        // same picture turned into unity's axes. our own shader asks in source's, unity's probes don't know about that.
        internal Cubemap ReflectionCube(string path)
        {
            if (reflectionCubes.TryGetValue(path, out var cube)) return cube;
            if (Read(path) is byte[] bytes) cube = DecodeCubemap(bytes, path, true);
            if (cube) own(cube);
            else if (path.EndsWith(".hdr.vtf", StringComparison.OrdinalIgnoreCase))
                cube = ReflectionCube(path.Substring(0, path.Length - 8) + ".vtf");
            reflectionCubes[path] = cube;
            return cube;
        }

        private static Vector3 TexelDirection(int face, float a, float b) => face switch
        {
            0 => new Vector3(1, -b, -a),
            1 => new Vector3(-1, -b, a),
            2 => new Vector3(a, 1, b),
            3 => new Vector3(a, -1, -b),
            4 => new Vector3(a, -b, 1),
            _ => new Vector3(-a, -b, -1)
        };

        private static Color[][] SwapUpAxis(Color[][] faces, int side)
        {
            var turned = new Color[6][];
            for (int face = 0; face < 6; face++)
            {
                turned[face] = new Color[side * side];
                for (int y = 0; y < side; y++)
                    for (int x = 0; x < side; x++)
                    {
                        var to = TexelDirection(face, (x + .5f) * 2f / side - 1f, (y + .5f) * 2f / side - 1f);
                        var (u, up, v) = (to.x, to.z, to.y);
                        var (from, a, b) = Mathf.Abs(u) == 1f ? (u > 0 ? 0 : 1, u > 0 ? -v : v, -up) :
                            Mathf.Abs(up) == 1f ? (up > 0 ? 2 : 3, u, up > 0 ? v : -v) : (v > 0 ? 4 : 5, v > 0 ? u : -u, -up);
                        int col = Mathf.Clamp((int)((a + 1f) * .5f * side), 0, side - 1), row = Mathf.Clamp((int)((b + 1f) * .5f * side), 0, side - 1);
                        turned[face][y * side + x] = faces[from][row * side + col];
                    }
            }
            return turned;
        }

        internal Cubemap Cubemap(string path)
        {
            if (path == null) return null;
            if (cubemaps.TryGetValue(path, out var cube)) return cube;
            try
            {
                if (Read(path) is byte[] bytes)
                {
                    cube = DecodeCubemap(bytes, path);
                }
                if (cube)
                {
                    own(cube);
                    DecodedCubemaps++;
                }
            }
            catch (IOException error) { Log.Warn($"[Source] Could not read cubemap {path}: {error.Message}"); }
            if (!cube && path.EndsWith(".hdr.vtf", StringComparison.OrdinalIgnoreCase))
                cube = Cubemap(path.Substring(0, path.Length - 8) + ".vtf");
            cubemaps.Add(path, cube);
            return cube;
        }

        private static Cubemap DecodeCubemap(byte[] data, string path, bool unityAxes = false)
        {
            if (!ReadVtf(data, out var vtf) || vtf.Faces < 6 || vtf.Width != vtf.Height || vtf.Width > 1024 ||
                vtf.Depth != 1 || (vtf.Width & (vtf.Width - 1)) != 0) return null;
            int width = vtf.Width, mipCount = 1 + Mathf.FloorToInt(Mathf.Log(width, 2));
            if (vtf.Mipmaps > mipCount) return null;
            long dataSize = 0;
            for (int mip = 0; mip < vtf.Mipmaps; mip++)
                dataSize += (long)Size(vtf.Format, width >> mip, width >> mip) * vtf.Frames * vtf.Faces;
            if (vtf.Offset < 0 || vtf.Offset + dataSize > data.Length) return null;
            var cube = new Cubemap(width, TextureFormat.RGBAHalf, true) { name = path, filterMode = FilterMode.Trilinear };
            bool generateMips = vtf.Mipmaps != mipCount;
            var turning = unityAxes ? new Color[6][] : null;
            int offset = vtf.Offset;
            for (int mip = vtf.Mipmaps - 1; mip >= 0; mip--)
            {
                int side = width >> mip;
                int size = Size(vtf.Format, side, side);
                if (!generateMips || mip == 0)
                    for (int face = 0; face < 6; face++)
                    {
                        int start = offset + size * face;
                        var pixels = new Color[side * side];
                        if (vtf.Format is 24 or 25)
                        {
                            for (int i = 0; i < pixels.Length; i++)
                            {
                                int at = start + i * 8;
                                pixels[i] = new Color(HdrChannel(data, at, vtf.Format),
                                    HdrChannel(data, at + 2, vtf.Format), HdrChannel(data, at + 4, vtf.Format), 1);
                            }
                        }
                        else
                        {
                            var ldr = DecodePixels(data, start, side, side, vtf.Format);
                            for (int i = 0; i < pixels.Length; i++) pixels[i] = ((Color)ldr[i]).linear;
                        }
                        for (int row = 0; row < side / 2; row++)
                            for (int col = 0; col < side; col++)
                            {
                                int top = row * side + col, bottom = (side - 1 - row) * side + col;
                                (pixels[top], pixels[bottom]) = (pixels[bottom], pixels[top]);
                            }
                        if (turning != null) turning[face] = pixels;
                        else cube.SetPixels(pixels, (CubemapFace)face, mip);
                        if (turning == null || face != 5) continue;
                        var turned = SwapUpAxis(turning, side);
                        for (int i = 0; i < 6; i++) cube.SetPixels(turned[i], (CubemapFace)i, mip);
                    }
                offset += size * vtf.Faces * vtf.Frames;
            }
            cube.Apply(generateMips, true);
            return cube;

        }
    }
}
