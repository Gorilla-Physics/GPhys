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

namespace GPhys.Types.Maps.GoldSrc
{
    internal static class GoldSrcSprites
    {
        internal static (Texture2D[] Frames, bool Additive) Read(string path, Color tint, bool rotateBeam = false)
        {
            using var reader = new BinaryReader(File.OpenRead(path));
            if (reader.ReadUInt32() != 0x50534449 || reader.ReadInt32() != 2)
                throw new InvalidDataException("Expected a version 2 GoldSrc sprite.");
            reader.ReadInt32();
            int mode = reader.ReadInt32();
            reader.BaseStream.Position = 28;
            int frames = reader.ReadInt32();
            reader.BaseStream.Position = 40;
            int colors = reader.ReadUInt16();
            if (frames is < 1 or > 512 || colors is < 1 or > 256)
                throw new InvalidDataException("Invalid GoldSrc sprite frame or palette count.");
            var palette = reader.ReadBytes(colors * 3);
            if (palette.Length != colors * 3) throw new EndOfStreamException();
            var textures = new List<Texture2D>(frames);
            try
            {
                for (int i = 0; i < frames; i++)
                {
                    int type = reader.ReadInt32();
                    if (type == 0) { textures.Add(ReadFrame()); continue; }
                    int count = reader.ReadInt32();
                    if (count < 1 || textures.Count + count > 512) throw new InvalidDataException("Invalid sprite frame group.");
                    reader.BaseStream.Position += count * 4;
                    for (int j = 0; j < count; j++) textures.Add(ReadFrame());
                }
                return (textures.ToArray(), mode == 1);
            }
            catch
            {
                foreach (var texture in textures) UnityEngine.Object.Destroy(texture);
                throw;
            }

            Texture2D ReadFrame()
            {
                reader.BaseStream.Position += 8;
                int width = reader.ReadInt32(), height = reader.ReadInt32();
                if (width is < 1 or > 2048 || height is < 1 or > 2048) throw new InvalidDataException("Invalid sprite dimensions.");
                var indices = reader.ReadBytes(width * height);
                if (indices.Length != width * height) throw new EndOfStreamException();
                var pixels = new Color32[indices.Length];
                for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    byte index = indices[y * width + x];
                    int rgb = (mode == 2 ? colors - 1 : Mathf.Min(index, colors - 1)) * 3;
                    byte alpha = mode == 2 ? index : mode == 3 && index == 255 ? (byte)0 : (byte)255;
                    int pixel = rotateBeam ? x * height + y : (height - y - 1) * width + x;
                    pixels[pixel] = new Color32((byte)(palette[rgb] * tint.r),
                        (byte)(palette[rgb + 1] * tint.g), (byte)(palette[rgb + 2] * tint.b), alpha);
                }
                var texture = new Texture2D(rotateBeam ? height : width, rotateBeam ? width : height, TextureFormat.RGBA32, false)
                    { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                texture.SetPixelData(pixels, 0);
                texture.Apply(false, true);
                return texture;
            }
        }
    }
}
