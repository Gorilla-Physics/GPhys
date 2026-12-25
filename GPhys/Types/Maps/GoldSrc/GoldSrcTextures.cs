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
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace GPhys.Types.Maps.GoldSrc
{
    internal sealed class GoldSrcTexture
    {
        internal int Width, Height;
        internal byte[][] Mips;

        internal static string ReadName(byte[] bytes, int offset)
        {
            int length = 0;
            while (length < 16 && bytes[offset + length] != 0) length++;
            return Encoding.ASCII.GetString(bytes, offset, length);
        }

        internal static GoldSrcTexture ReadMip(byte[] bytes, int start, byte[] colourCurve, bool decal = false)
        {
            var data = bytes.AsSpan(start);
            int width = BinaryPrimitives.ReadInt32LittleEndian(data.Slice(16));
            int height = BinaryPrimitives.ReadInt32LittleEndian(data.Slice(20));
            int lastMip = BinaryPrimitives.ReadInt32LittleEndian(data.Slice(36));
            if (lastMip == 0) return null;
            if (width < 8 || width > 2048 || height < 8 || height > 2048 || lastMip < 40)
                throw new InvalidDataException("Invalid GoldSrc mip texture dimensions.");
            long paletteStart = (long)lastMip + (width >> 3) * (height >> 3);
            if (paletteStart + 2 > data.Length) throw new InvalidDataException("Truncated GoldSrc mip palette.");
            int palette = (int)paletteStart;
            int colours = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(palette));
            palette += 2;
            if (colours == 0 || colours > 256 || palette + 3 * colours > data.Length)
                throw new InvalidDataException("Invalid GoldSrc mip palette.");

            bool masked = data[0] == '{';
            int last = palette + (colours - 1) * 3;
            bool gradient = decal && masked && colours == 256 &&
                (data[last] != 0 || data[last + 1] != 0 || data[last + 2] != 255);
            var result = new GoldSrcTexture { Width = width, Height = height, Mips = new byte[4][] };
            for (int m = 0; m < result.Mips.Length; m++)
            {
                int w = width >> m, h = height >> m;
                int offset = BinaryPrimitives.ReadInt32LittleEndian(data.Slice(24 + m * 4));
                if (offset < 40 || (long)offset + w * h > paletteStart)
                    throw new InvalidDataException("Invalid GoldSrc mip level offset.");
                var rgba = result.Mips[m] = new byte[w * h * 4];
                for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int colour = data[offset + (h - y - 1) * w + x];
                    if (colour >= colours) throw new InvalidDataException("Invalid GoldSrc colour index.");
                    int src = gradient ? last : palette + colour * 3;
                    int dst = (y * w + x) * 4;
                    bool transparent = !gradient && masked && colour == 255;
                    rgba[dst] = transparent ? (byte)0 : colourCurve[data[src]];
                    rgba[dst + 1] = transparent ? (byte)0 : colourCurve[data[src + 1]];
                    rgba[dst + 2] = transparent ? (byte)0 : colourCurve[data[src + 2]];
                    rgba[dst + 3] = gradient ? (byte)colour : transparent ? (byte)0 : (byte)255;
                }
            }
            return result;
        }

        internal static GoldSrcTexture ReadTga(string path, byte[] colourCurve, int quarterTurn)
        {
            using var input = new BinaryReader(File.OpenRead(path));
            int idBytes = input.ReadByte();
            int colourMap = input.ReadByte();
            int type = input.ReadByte();
            input.BaseStream.Position = 12;
            int width = input.ReadUInt16(), height = input.ReadUInt16();
            int channels = input.ReadByte() / 8;
            byte descriptor = input.ReadByte();
            if (colourMap != 0 || type is not (2 or 10) || channels is not (3 or 4) ||
                width < 1 || height < 1 || width > 2048 || height > 2048)
                throw new InvalidDataException($"Unsupported GoldSrc sky texture '{Path.GetFileName(path)}'.");
            input.BaseStream.Position += idBytes;
            int outputWidth = quarterTurn == 0 ? width : height;
            var rgba = new byte[width * height * 4];
            int written = 0;
            while (written < width * height)
            {
                int header = type == 10 ? input.ReadByte() : 0;
                int count = (header & 127) + 1;
                bool repeated = (header & 128) != 0;
                if (written + count > width * height) throw new InvalidDataException("Invalid TGA run length.");
                byte r = 0, g = 0, b = 0, a = 255;
                for (int i = 0; i < count; i++, written++)
                {
                    if (i == 0 || !repeated)
                    {
                        b = input.ReadByte();
                        g = input.ReadByte();
                        r = input.ReadByte();
                        a = channels == 4 ? input.ReadByte() : (byte)255;
                    }
                    int x = written % width, y = written / width;
                    if ((descriptor & 16) != 0) x = width - x - 1;
                    if ((descriptor & 32) != 0) y = height - y - 1;
                    if (quarterTurn > 0) (x, y) = (height - 1 - y, x);
                    if (quarterTurn < 0) (x, y) = (y, width - 1 - x);
                    int pixel = (y * outputWidth + x) * 4;
                    rgba[pixel] = colourCurve[r];
                    rgba[pixel + 1] = colourCurve[g];
                    rgba[pixel + 2] = colourCurve[b];
                    rgba[pixel + 3] = a;
                }
            }
            return new GoldSrcTexture { Width = outputWidth, Height = quarterTurn == 0 ? height : width, Mips = new[] { rgba } };
        }
    }

    internal sealed class GoldSrcWads : IDisposable
    {
        private readonly List<BinaryReader> readers = new();
        private readonly Dictionary<string, (BinaryReader Reader, int Offset, int Size)> entries = new(StringComparer.OrdinalIgnoreCase);
        private readonly byte[] colourCurve;

        internal GoldSrcWads(string[] directories, string worldWads, byte[] colourCurve)
        {
            this.colourCurve = colourCurve;
            var files = directories.Where(Directory.Exists).SelectMany(directory => Directory.EnumerateFiles(directory, "*.wad"))
                .GroupBy(file => Path.GetFileName(file), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);
            foreach (string requested in worldWads.Split(';'))
            {
                string reference = requested.Trim();
                int delimiter = Math.Max(reference.LastIndexOf('/'), reference.LastIndexOf('\\'));
                string name = reference.Substring(delimiter + 1);
                if (files.TryGetValue(name, out var file))
                {
                    Add(file);
                    files.Remove(name);
                }
            }
            foreach (var file in files.OrderBy(entry => entry.Key, StringComparer.OrdinalIgnoreCase))
                Add(file.Value);
        }

        private void Add(string path)
        {
            var reader = new BinaryReader(File.OpenRead(path));
            readers.Add(reader);
            var stream = reader.BaseStream;
            if (stream.Length < 12 || Encoding.ASCII.GetString(reader.ReadBytes(4)) != "WAD3") return;
            int count = reader.ReadInt32(), directory = reader.ReadInt32();
            if (count < 0 || directory < 12 || directory + 32L * count > stream.Length) return;
            stream.Position = directory;
            for (int i = 0; i < count; i++)
            {
                int offset = reader.ReadInt32(), size = reader.ReadInt32();
                reader.ReadInt32();
                int type = reader.ReadByte(), compression = reader.ReadByte();
                reader.ReadInt16();
                string name = GoldSrcTexture.ReadName(reader.ReadBytes(16), 0);
                if (type == 0x43 && compression == 0 && offset >= 12 && size >= 40 && (long)offset + size <= stream.Length)
                    entries.TryAdd(name, (reader, offset, size));
            }
        }

        internal GoldSrcTexture Load(string name, bool decal = false)
        {
            if (!entries.TryGetValue(name, out var entry)) return null;
            entry.Reader.BaseStream.Position = entry.Offset;
            return GoldSrcTexture.ReadMip(entry.Reader.ReadBytes(entry.Size), 0, colourCurve, decal);
        }

        public void Dispose()
        {
            foreach (var reader in readers) reader.Dispose();
        }
    }
}
