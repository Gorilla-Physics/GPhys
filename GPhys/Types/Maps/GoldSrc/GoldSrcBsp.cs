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
using System.Text;
using UnityEngine;

namespace GPhys.Types.Maps.GoldSrc
{
    internal sealed class GoldSrcBsp
    {
        internal const float UnitsToMetres = .019f;
        private readonly (int Start, int Length)[] lumps = new (int, int)[15];
        internal readonly List<MapEntity> Entities;
        internal readonly MapEntity World;
        internal readonly MapEntity PlayerSpawn;
        internal readonly GoldSrcSurface[] Surfaces;
        internal readonly string[] TextureNames;
        internal readonly GoldSrcTexture[] Textures;
        internal readonly byte[] Lighting;
        internal readonly GoldSrcModel[] Models;
        internal readonly GoldSrcColor Colours;
        internal readonly HashSet<string> MissingTextures = new(StringComparer.OrdinalIgnoreCase);
        private readonly (Vector3 Normal, float Distance)[] planes;
        private readonly (int Plane, short Front, short Back)[] nodes;
        private readonly int[] contents;
        private readonly int worldHeadNode;
        internal readonly GoldSrcClipHull PlayerClips;

        internal sealed class GoldSrcSurface
        {
            internal Vector3[] Points;
            internal Vector3 Normal;
            internal Vector2[] UV;
            internal int Texture, LightOffset;
            internal uint Styles;
            internal bool Special;
        }

        internal readonly struct GoldSrcModel
        {
            internal readonly int FirstFace, FaceCount;
            internal GoldSrcModel(int first, int count) => (FirstFace, FaceCount) = (first, count);
        }

        private GoldSrcBsp(BinaryReader input, string[] gameDirectories)
        {
            Entities = ReadEntities(input, lumps);
            World = Entities.FirstOrDefault(entity => entity.ClassName == "worldspawn") ??
                throw new InvalidDataException("The BSP has no worldspawn entity.");
            PlayerSpawn = FindSpawn("info_player_start") ?? FindSpawn("info_player_deathmatch") ?? FindSpawn("info_player_coop");

            byte[] textureBytes = Bytes(input, 2);
            using var table = new BinaryReader(new MemoryStream(textureBytes));
            int textureCount = table.ReadInt32();
            if (textureCount < 0 || textureCount > (textureBytes.Length - 4) / 4)
                throw new InvalidDataException("Invalid BSP texture table.");
            TextureNames = new string[textureCount];
            Textures = new GoldSrcTexture[textureCount];
            Colours = GoldSrcColor.Read(gameDirectories);
            using var wads = new GoldSrcWads(gameDirectories, World.Get("wad"), Colours.Texture);
            for (int i = 0; i < textureCount; i++)
            {
                table.BaseStream.Position = 4 + 4 * i;
                int offset = table.ReadInt32();
                if (offset == -1) continue;
                if (offset < 0 || offset > textureBytes.Length - 40)
                    throw new InvalidDataException("Invalid BSP mip texture offset.");
                string name = GoldSrcTexture.ReadName(textureBytes, offset);
                TextureNames[i] = name;
                Textures[i] = GoldSrcTexture.ReadMip(textureBytes, offset, Colours.Texture) ?? wads.Load(name);
                if (Textures[i] == null) MissingTextures.Add(name);
            }

            planes = Read(input, 1, 20, reader =>
            {
                var normal = Vector(reader);
                float distance = reader.ReadSingle();
                reader.ReadInt32();
                return (ToDirection(normal), distance * UnitsToMetres);
            });
            nodes = Read(input, 5, 24, reader =>
            {
                var node = (reader.ReadInt32(), reader.ReadInt16(), reader.ReadInt16());
                reader.BaseStream.Position += 16;
                return node;
            });
            contents = Read(input, 10, 28, reader =>
            {
                int content = reader.ReadInt32();
                reader.BaseStream.Position += 24;
                return content;
            });
            var vertices = Read(input, 3, 12, Vector);
            var axes = Read(input, 6, 40, reader =>
                (S: Axis(reader), T: Axis(reader), Texture: reader.ReadInt32(), Flags: reader.ReadInt32()));
            var edges = Read(input, 12, 4, reader => (From: reader.ReadUInt16(), To: reader.ReadUInt16()));
            var surfaceEdges = Read(input, 13, 4, reader => reader.ReadInt32());
            Lighting = Bytes(input, 8);
            Surfaces = Read(input, 7, 20, reader =>
            {
                ushort plane = reader.ReadUInt16();
                short side = reader.ReadInt16();
                int first = reader.ReadInt32();
                int count = reader.ReadUInt16();
                int axis = reader.ReadUInt16();
                uint styles = reader.ReadUInt32();
                int light = reader.ReadInt32();
                if (plane >= planes.Length || axis >= axes.Length || first < 0 || count < 3 ||
                    (long)first + count > surfaceEdges.Length || count > 4096)
                    throw new InvalidDataException("Invalid BSP face.");
                var mapping = axes[axis];
                var points = new Vector3[count];
                var uv = new Vector2[count];
                for (int i = 0; i < count; i++)
                {
                    int edgeId = surfaceEdges[first + i];
                    if (edgeId == int.MinValue || Math.Abs(edgeId) >= edges.Length)
                        throw new InvalidDataException("Invalid BSP surfedge.");
                    int vertex = edgeId >= 0 ? edges[edgeId].From : edges[-edgeId].To;
                    if (vertex >= vertices.Length) throw new InvalidDataException("Invalid BSP edge vertex.");
                    var p = vertices[vertex];
                    points[i] = ToWorld(p);
                    uv[i] = new Vector2(TexelCoordinate(mapping.S, p), TexelCoordinate(mapping.T, p));
                }
                return new GoldSrcSurface
                {
                    Points = points, UV = uv, Normal = planes[plane].Normal * (side == 0 ? 1f : -1f),
                    Styles = styles, Texture = mapping.Texture, LightOffset = light, Special = (mapping.Flags & 1) != 0
                };
            });
            if (lumps[14].Length < 64) throw new InvalidDataException("The BSP has no world model.");
            input.BaseStream.Position = lumps[14].Start + 36;
            worldHeadNode = input.ReadInt32();
            int standingClip = input.ReadInt32();
            input.ReadInt32();
            int crouchingClip = input.ReadInt32();
            if (TextureNames.Any(name => string.Equals(name, "clip", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(name, "playerclip", StringComparison.OrdinalIgnoreCase)))
            {
                var clipNodes = Read(input, 9, 8, reader => (reader.ReadInt32(), reader.ReadInt16(), reader.ReadInt16()));
                PlayerClips = new GoldSrcClipHull(planes, clipNodes, standingClip, crouchingClip);
            }
            Models = Read(input, 14, 64, reader =>
            {
                reader.BaseStream.Position += 56;
                int first = reader.ReadInt32(), count = reader.ReadInt32();
                if (first < 0 || count < 0 || (long)first + count > Surfaces.Length)
                    throw new InvalidDataException("Invalid BSP brush model face range.");
                return new GoldSrcModel(first, count);
            });
            if (Models.Length == 0) throw new InvalidDataException("The BSP has no world model.");
        }

        internal bool IsSolid(Vector3 position)
        {
            int child = worldHeadNode;
            for (int remaining = nodes.Length; child >= 0 && remaining > 0; remaining--)
            {
                if (child >= nodes.Length) throw new InvalidDataException("Invalid BSP world node.");
                var node = nodes[child];
                if ((uint)node.Plane >= (uint)planes.Length) throw new InvalidDataException("Invalid BSP node plane.");
                var plane = planes[node.Plane];
                child = Vector3.Dot(position, plane.Normal) >= plane.Distance ? node.Front : node.Back;
            }
            if (child >= 0 || ~child >= contents.Length) throw new InvalidDataException("Invalid BSP world leaf.");
            return contents[~child] == -2;
        }

        internal static GoldSrcBsp Load(string path, string[] gameDirectories)
        {
            using var reader = new BinaryReader(File.OpenRead(path));
            return new GoldSrcBsp(reader, gameDirectories);
        }

        internal static List<MapEntity> ReadEntities(string path)
        {
            using var reader = new BinaryReader(File.OpenRead(path));
            return ReadEntities(reader, new (int, int)[15]);
        }

        private static List<MapEntity> ReadEntities(BinaryReader reader, (int Start, int Length)[] directory)
        {
            if (reader.BaseStream.Length < 124 || reader.ReadInt32() != 30)
                throw new InvalidDataException("Expected a version 30 GoldSrc BSP.");
            for (int i = 0; i < directory.Length; i++)
            {
                int start = reader.ReadInt32(), size = reader.ReadInt32();
                if (start < 0 || size < 0 || (long)start + size > reader.BaseStream.Length)
                    throw new InvalidDataException($"BSP lump {i} is outside the file.");
                directory[i] = (start, size);
            }

            byte[] entityBytes = Bytes(reader, directory[0]);
            if (directory[0].Length % 20 == 0 && !LooksLikeEntities(entityBytes))
            {
                byte[] alternate = Bytes(reader, directory[1]);
                if (LooksLikeEntities(alternate))
                {
                    (directory[0], directory[1]) = (directory[1], directory[0]);
                    entityBytes = alternate;
                }
            }
            return MapEntity.Read(Encoding.GetEncoding(28591).GetString(entityBytes));
        }

        private static bool LooksLikeEntities(byte[] bytes)
        {
            int index = 0;
            while (index < bytes.Length && bytes[index] is 9 or 10 or 13 or 32) index++;
            if (index >= bytes.Length || bytes[index++] != '{') return false;
            while (index < bytes.Length && bytes[index] is 9 or 10 or 13 or 32) index++;
            return index < bytes.Length && bytes[index] == '"';
        }

        internal static Vector3 ToWorld(Vector3 position) => ToDirection(position) * UnitsToMetres;
        private static Vector3 ToDirection(Vector3 position) => new(position.x, position.z, position.y);
        private MapEntity FindSpawn(string name) =>
            Entities.FirstOrDefault(entity => entity.ClassName == name && entity.TryGetOrigin(out _));

        private byte[] Bytes(BinaryReader reader, int index) => Bytes(reader, lumps[index]);

        private static byte[] Bytes(BinaryReader reader, (int Start, int Length) lump)
        {
            reader.BaseStream.Position = lump.Start;
            return reader.ReadBytes(lump.Length);
        }

        private T[] Read<T>(BinaryReader reader, int index, int stride, Func<BinaryReader, T> read)
        {
            var lump = lumps[index];
            if (lump.Length % stride != 0) throw new InvalidDataException($"Invalid BSP lump {index} length.");
            reader.BaseStream.Position = lump.Start;
            var result = new T[lump.Length / stride];
            for (int i = 0; i < result.Length; i++) result[i] = read(reader);
            return result;
        }

        private static Vector3 Vector(BinaryReader reader)
        {
            var result = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
            if (!float.IsFinite(result.x) || !float.IsFinite(result.y) || !float.IsFinite(result.z))
                throw new InvalidDataException("Invalid BSP vector.");
            return result;
        }

        private static Vector4 Axis(BinaryReader reader)
        {
            var direction = Vector(reader);
            return new Vector4(direction.x, direction.y, direction.z, reader.ReadSingle());
        }

        private static float TexelCoordinate(Vector4 axis, Vector3 position) =>
            (float)((double)axis.x * position.x + (double)axis.y * position.y + (double)axis.z * position.z + axis.w);
    }
}
