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
using System.Linq;
using System.Text;
using GPhys.Types.Maps.GoldSrc;
using UnityEngine;

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourceBsp
    {
        private const uint Magic = 0x50534256;
        internal const float Units = GoldSrcBsp.UnitsToMetres;
        internal const int Sky = 6, Invisible = 128 | 512, NoLight = 1024, BumpLight = 2048;
        internal const int Trigger = 0x40, Hint = 0x100;
        internal const int Water = 0x20;

        internal sealed class Entity
        {
            internal readonly MapEntity Keys = new();
            internal readonly List<(string Name, string Connection)> Outputs = new();
            internal string Kind => Keys.Get("classname").ToLowerInvariant();
            internal Vector3 Origin => Keys.TryGetOrigin(out var origin) ? origin : Vector3.zero;
            internal Vector3 Position => World(Origin);
            internal uint SpawnFlags => uint.TryParse(Keys.Get("spawnflags"), NumberStyles.Integer, CultureInfo.InvariantCulture, out uint flags) ? flags : 0;
            internal bool HasFlag(uint flag) => (SpawnFlags & flag) != 0;
        }

        internal readonly struct Axes
        {
            internal readonly Vector4 U;
            internal readonly Vector4 V;

            internal Axes(Vector4 u, Vector4 v)
            {
                U = u;
                V = v;
            }
            internal Vector2 Project(Vector3 p) => new(Vector4.Dot(U, new Vector4(p.x, p.y, p.z, 1)),
                Vector4.Dot(V, new Vector4(p.x, p.y, p.z, 1)));
        }

        internal readonly struct MaterialInfo
        {
            internal readonly string Name;
            internal readonly int Width;
            internal readonly int Height;

            internal MaterialInfo(string name, int width, int height)
            {
                Name = name;
                Width = width;
                Height = height;
            }
        }
        internal readonly struct Surface
        {
            internal readonly Axes Texture;
            internal readonly Axes Light;
            internal readonly int Flags;
            internal readonly int Material;

            internal Surface(Axes texture, Axes light, int flags, int material)
            {
                Texture = texture;
                Light = light;
                Flags = flags;
                Material = material;
            }
        }
        internal readonly struct Face
        {
            internal readonly int Plane;
            internal readonly bool Back;
            internal readonly int FirstEdge;
            internal readonly int EdgeCount;
            internal readonly int Surface;
            internal readonly int Displacement;
            internal readonly uint Styles;
            internal readonly int LightOffset;
            internal readonly Vector2Int LightMin;
            internal readonly Vector2Int LightSize;
            internal int LightStyle(int index) => (int)(Styles >> (index * 8)) & 255;
            internal int LightStyleCount
            {
                get
                {
                    int count = 0;
                    while (count < 4 && LightStyle(count) != 255) count++;
                    return count;
                }
            }

            internal Face(int plane, bool back, int firstEdge, int edgeCount, int surface, int displacement, uint styles, int lightOffset, Vector2Int lightMin, Vector2Int lightSize)
            {
                Plane = plane;
                Back = back;
                FirstEdge = firstEdge;
                EdgeCount = edgeCount;
                Surface = surface;
                Displacement = displacement;
                Styles = styles;
                LightOffset = lightOffset;
                LightMin = lightMin;
                LightSize = lightSize;
            }
        }
        internal readonly struct Model
        {
            internal readonly Vector3 Min, Max;
            internal readonly Vector3 Origin;
            internal readonly int HeadNode;
            internal readonly int FirstFace;
            internal readonly int FaceCount;

            internal Model(Vector3 min, Vector3 max, Vector3 origin, int headNode, int firstFace, int faceCount)
            {
                Min = min;
                Max = max;
                Origin = origin;
                HeadNode = headNode;
                FirstFace = firstFace;
                FaceCount = faceCount;
            }
        }
        internal readonly struct Displacement
        {
            internal readonly Vector3 Start;
            internal readonly int Vertex;
            internal readonly int Power;
            internal readonly int Contents;
            internal readonly uint[] AllowedVertices;

            internal readonly int CollisionFlags;

            internal Displacement(Vector3 start, int vertex, int power, int contents, uint[] allowedVertices, int flags)
            {
                Start = start;
                Vertex = vertex;
                Power = power;
                Contents = contents;
                AllowedVertices = allowedVertices;
                CollisionFlags = flags < 0 ? flags & 14 : 0;
            }
        }
        internal readonly struct DispVertex
        {
            internal readonly Vector3 Direction;
            internal readonly float Distance, Alpha;

            internal DispVertex(Vector3 direction, float distance, float alpha)
            {
                Direction = direction;
                Distance = distance;
                Alpha = alpha;
            }
        }
        internal readonly struct Leaf
        {
            internal readonly int Area;
            internal readonly int Contents;
            internal readonly int FirstFace;
            internal readonly int FaceCount;
            internal readonly int FirstBrush;
            internal readonly int BrushCount;
            internal readonly Vector3 Min, Max;
            internal readonly int Cluster;

            internal Leaf(int cluster, int area, int contents, Vector3 min, Vector3 max, int firstFace, int faceCount, int firstBrush, int brushCount)
            {
                Cluster = cluster;
                Area = area;
                Contents = contents;
                FirstFace = firstFace;
                FaceCount = faceCount;
                FirstBrush = firstBrush;
                BrushCount = brushCount;
                Min = min;
                Max = max;
            }
        }
        private readonly struct Lump
        {
            internal readonly int Offset;
            internal readonly int Length;
            internal readonly int Version;
            internal readonly int Uncompressed;

            internal Lump(int offset, int length, int version, int uncompressed)
            {
                Offset = offset;
                Length = length;
                Version = version;
                Uncompressed = uncompressed;
            }
        }
        private readonly struct Node
        {
            internal readonly int Plane;
            internal readonly int Front;
            internal readonly int Back;

            internal Node(int plane, int front, int back)
            {
                Plane = plane;
                Front = front;
                Back = back;
            }
        }
        internal readonly struct Brush
        {
            internal readonly int FirstSide;
            internal readonly int SideCount;
            internal readonly int Contents;

            internal Brush(int firstSide, int sideCount, int contents)
            {
                FirstSide = firstSide;
                SideCount = sideCount;
                Contents = contents;
            }
        }
        internal readonly struct StaticProp
        {
            internal readonly string Model;
            internal readonly Vector3 Origin;
            internal readonly Vector3 Angles;
            internal readonly byte Solid;
            internal readonly int Skin;
            internal readonly bool InSky, NoShadow;
            internal readonly Vector3? LightingOrigin;
            internal readonly int Index;

            internal StaticProp(string model, Vector3 origin, Vector3 angles, byte solid, int skin, bool inSky, bool noShadow, Vector3? lightingOrigin, int index)
            {
                Model = model;
                Origin = origin;
                Angles = angles;
                Solid = solid;
                Skin = skin;
                InSky = inSky;
                NoShadow = noShadow;
                LightingOrigin = lightingOrigin;
                Index = index;
            }
        }

        internal Entity[] Entities { get; }
        internal Vector3[] Vertices { get; }
        internal (Vector3 Normal, float Distance)[] Planes { get; }
        internal Surface[] Surfaces { get; }
        internal MaterialInfo[] Materials { get; }
        internal Face[] Faces { get; }
        internal Model[] Models { get; }
        internal Displacement[] Displacements { get; }
        internal DispVertex[] DisplacementVertices { get; }
        internal Brush[] Brushes { get; }
        internal (int Plane, int Surface, bool Bevel)[] BrushSides { get; }
        internal StaticProp[] Props { get; }
        internal byte[] Lighting { get; }
        internal Dictionary<int, int> LightChartEnds { get; }
        internal Vector3Int[] Cubemaps { get; }
        private readonly byte[] ambientSamples, legacyAmbient, leafCubes;
        private readonly (ushort Count, ushort First)[] ambientIndex;
        internal bool HasHdrLighting { get; }
        internal byte[] Pak { get; }
        internal byte[] Overlays { get; }
        internal byte[] WaterOverlays { get; }
        internal byte[] OverlayFades { get; }
        internal byte[] Details { get; }
        internal Entity SkyCamera { get; }
        internal HashSet<int> SkyFaces { get; } = new();
        internal int Version { get; }
        private readonly Node[] nodes;
        private readonly Leaf[] leaves;
        private readonly byte[] visibility;
        private readonly ushort[] leafBrushes;
        private readonly ushort[] leafFaces;
        private readonly (int Start, int End)[] edges;
        private readonly int[] surfaceEdges;

        internal static bool IsSupported(string path)
        {
            try
            {
                using var input = new BinaryReader(File.OpenRead(path));
                if (input.BaseStream.Length < 1036 || input.ReadUInt32() != Magic || input.ReadInt32() is < 19 or > 21)
                    return false;
                int offset = input.ReadInt32(), length = input.ReadInt32();
                if (offset < 1036 || length <= 0 || offset > input.BaseStream.Length - length) return false;
                input.BaseStream.Position = offset;
                for (int i = 0; i < Math.Min(length, 256); i++)
                {
                    byte value = input.ReadByte();
                    if (value is 9 or 10 or 13 or 32) continue;
                    return value == '{';
                }
                return false;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        internal string MapName { get; private set; }
        internal static SourceBsp Read(string path) => Read(File.ReadAllBytes(path), path);
        internal static SourceBsp Read(byte[] bytes, string path) =>
            new(bytes) { MapName = System.IO.Path.GetFileNameWithoutExtension(path) };
        internal static SourceBsp Read(byte[] bytes) => new(bytes);
        internal static bool HasSupportedHeader(byte[] prefix) => prefix?.Length >= 8 &&
            BitConverter.ToUInt32(prefix, 0) == Magic && BitConverter.ToInt32(prefix, 4) is >= 19 and <= 21;

        private SourceBsp(byte[] data)
        {
            using var header = new BinaryReader(new MemoryStream(data, false));
            if (data.Length < 1036 || header.ReadUInt32() != Magic || (Version = header.ReadInt32()) is < 19 or > 21)
                throw new InvalidDataException("Expected a Source 1 VBSP version 19 through 21.");
            var lumps = new Lump[64];
            for (int i = 0; i < lumps.Length; i++)
                lumps[i] = new Lump(header.ReadInt32(), header.ReadInt32(), header.ReadInt32(), header.ReadInt32());

            using var names = Open(43);
            byte[] strings = names.ReadBytes(lumps[43].Length);
            int[] offsets = Records(44, 4, r => r.ReadInt32());
            Materials = Records(2, 32, r =>
            {
                r.ReadBytes(12);
                int name = r.ReadInt32();
                int width = r.ReadInt32(), height = r.ReadInt32();
                return (uint)name < offsets.Length
                    ? new MaterialInfo(NameAt(strings, offsets[name]), Math.Clamp(width, 1, 8192), Math.Clamp(height, 1, 8192))
                    : new MaterialInfo("missing", 1, 1);
            });
            Entities = ReadEntities(Encoding.UTF8.GetString(Bytes(0)));
            Vertices = Records(3, 12, Vector);
            Planes = Records(1, 20, r => (Vector(r), r.ReadSingle()));
            nodes = Records(5, 32, r => new Node(r.ReadInt32(), r.ReadInt32(), r.ReadInt32()));
            bool legacyLeaves = lumps[10].Version == 0;
            leaves = Records(10, legacyLeaves ? 56 : 32, r =>
            {
                int contents = r.ReadInt32();
                int cluster = r.ReadInt16();
                int area = r.ReadUInt16() & 511;
                var min = new Vector3(r.ReadInt16(), r.ReadInt16(), r.ReadInt16());
                var max = new Vector3(r.ReadInt16(), r.ReadInt16(), r.ReadInt16());
                return new Leaf(cluster, area, contents, min, max, r.ReadUInt16(), r.ReadUInt16(), r.ReadUInt16(), r.ReadUInt16());
            });
            visibility = Bytes(4);
            leafFaces = Records(16, 2, r => r.ReadUInt16());
            leafBrushes = Records(17, 2, r => r.ReadUInt16());
            edges = Records(12, 4, r => ((int)r.ReadUInt16(), (int)r.ReadUInt16()));
            surfaceEdges = Records(13, 4, r => r.ReadInt32());
            Brushes = Records(18, 12, r => new Brush(r.ReadInt32(), r.ReadInt32(), r.ReadInt32()));
            BrushSides = Records(19, 8, r =>
            {
                int plane = r.ReadUInt16();
                int surface = r.ReadInt16();
                r.ReadInt16();
                return (plane, surface, r.ReadInt16() != 0);
            });
            Surfaces = Records(6, 72, r => new Surface(new Axes(Vector4At(r), Vector4At(r)),
                new Axes(Vector4At(r), Vector4At(r)), r.ReadInt32(), r.ReadInt32()));
            HasHdrLighting = lumps[53].Length > 0 && lumps[58].Length > 0 &&
                lumps[53].Uncompressed == 0 && lumps[58].Uncompressed == 0;
            Faces = Records(HasHdrLighting ? 58 : 7, 56, ReadFace);
            Lighting = Bytes(HasHdrLighting ? 53 : 8);
            int ambientIndexLump = HasHdrLighting ? 51 : 52, ambientSampleLump = HasHdrLighting ? 55 : 56;
            if (!CanReadAmbient(ambientIndexLump, ambientSampleLump))
            {
                ambientIndexLump = 103 - ambientIndexLump;
                ambientSampleLump = 111 - ambientSampleLump;
            }
            if (CanReadAmbient(ambientIndexLump, ambientSampleLump))
            {
                byte[] index = DecodedBytes(ambientIndexLump);
                ambientIndex = new (ushort, ushort)[leaves.Length];
                for (int i = 0; i < ambientIndex.Length; i++)
                    ambientIndex[i] = (BitConverter.ToUInt16(index, i * 4), BitConverter.ToUInt16(index, i * 4 + 2));
                ambientSamples = DecodedBytes(ambientSampleLump);
            }
            else if (LeafCubes(55) || LeafCubes(56))
                // episode one was built in between, one cube per leaf and no index at all.
                leafCubes = DecodedBytes(HasHdrLighting && LeafCubes(55) || !LeafCubes(56) ? 55 : 56);
            else if (legacyLeaves)
                legacyAmbient = Bytes(10);
            int lightLump = HasHdrLighting && lumps[54].Length > 0 ? 54 : 15;
            ReadWorldLights(DecodedBytes(lightLump));
            LightChartEnds = new Dictionary<int, int>();
            int end = Lighting.Length;
            foreach (var face in Faces.Where(face => face.LightOffset >= 0 && face.LightOffset < Lighting.Length)
                .OrderByDescending(face => face.LightOffset))
            {
                if (!LightChartEnds.TryAdd(face.LightOffset, end)) continue;
                end = face.LightOffset - face.LightStyleCount * 4;
            }
            Models = Records(14, 48, r => new Model(Vector(r), Vector(r), Vector(r), r.ReadInt32(), r.ReadInt32(), r.ReadInt32()));
            if (Models.Length == 0) throw new InvalidDataException("The BSP has no world model.");
            Displacements = Records(26, 176, r =>
            {
                var start = Vector(r);
                int vertex = r.ReadInt32();
                r.ReadInt32();
                int power = r.ReadInt32();
                int flags = r.ReadInt32();
                r.ReadSingle();
                int contents = r.ReadInt32();
                r.ReadBytes(100);
                var allowed = new uint[10];
                for (int i = 0; i < allowed.Length; i++) allowed[i] = r.ReadUInt32();
                return new Displacement(start, vertex, power, contents, allowed, flags);
            });
            DisplacementVertices = Records(33, 20, r => new DispVertex(Vector(r), r.ReadSingle(), r.ReadSingle()));
            Cubemaps = Records(42, 16, r => new Vector3Int(r.ReadInt32(), r.ReadInt32(), r.ReadInt32()));
            Pak = Bytes(40);
            SkyCamera = Entities.FirstOrDefault(entity => entity.Kind == "sky_camera");
            int skyArea = SkyCamera != null ? AreaAt(SkyCamera.Origin) : -1;
            if (skyArea > 0)
                foreach (var leaf in leaves.Where(leaf => leaf.Area == skyArea))
                    for (int i = 0; i < leaf.FaceCount; i++) SkyFaces.Add(Index(leafFaces, leaf.FirstFace + i));
            if (skyArea > 0 && Models.Length > 0)
                for (int i = 0; i < Models[0].FaceCount; i++)
                {
                    int faceIndex = Models[0].FirstFace + i;
                    var face = Index(Faces, faceIndex);
                    if (face.Displacement < 0 || SkyFaces.Contains(faceIndex)) continue;
                    if (DisplacementArea(face) == skyArea) SkyFaces.Add(faceIndex);
                }
            Props = ReadProps(header, Open(35), skyArea, leaves);
            Details = DetailLump(header, Open(35));
            Overlays = DecodedBytes(45);
            WaterOverlays = DecodedBytes(50);
            OverlayFades = DecodedBytes(60);

            bool CanReadAmbient(int index, int sample)
            {
                int count = AmbientLength(sample);
                return AmbientLength(index) == leaves.Length * 4 && count > 0 && count % 28 == 0;
            }

            bool LeafCubes(int id) => leaves.Length > 0 && AmbientLength(id) == leaves.Length * 24;

            int AmbientLength(int id) => lumps[id].Uncompressed != 0 ? lumps[id].Uncompressed : lumps[id].Length;

            byte[] DecodedBytes(int id)
            {
                var lump = lumps[id];
                if (lump.Uncompressed == 0) return Bytes(id);
                if (lump.Offset < 0 || lump.Length < 22 || lump.Offset > data.Length - lump.Length ||
                    BitConverter.ToUInt32(data, lump.Offset) != 0x414d5a4c ||
                    BitConverter.ToInt32(data, lump.Offset + 4) != lump.Uncompressed)
                    throw new InvalidDataException($"Invalid compressed Source lump {id}.");
                return SourceLzma.Decode(data, lump.Offset, lump.Length);
            }
            BinaryReader Open(int id)
            {
                var lump = lumps[id];
                if (lump.Offset < 0 || lump.Length < 0 || lump.Offset > data.Length - lump.Length)
                    throw new InvalidDataException($"Source BSP lump {id} exceeds the file.");
                if (lump.Uncompressed != 0)
                    throw new NotSupportedException($"Source BSP lump {id} is compressed.");
                return new BinaryReader(new MemoryStream(data, lump.Offset, lump.Length, false));
            }

            byte[] Bytes(int id)
            {
                using var reader = Open(id);
                return reader.ReadBytes(lumps[id].Length);
            }

            T[] Records<T>(int id, int stride, Func<BinaryReader, T> read)
            {
                using var reader = Open(id);
                if (lumps[id].Length % stride != 0)
                    throw new InvalidDataException($"Unsupported record layout in Source BSP lump {id} (version {lumps[id].Version}).");
                var records = new T[lumps[id].Length / stride];
                for (int i = 0; i < records.Length; i++)
                {
                    reader.BaseStream.Position = i * stride;
                    records[i] = read(reader);
                }
                return records;
            }
        }

        private static Face ReadFace(BinaryReader reader)
        {
            int plane = reader.ReadUInt16();
            bool back = reader.ReadByte() != 0;
            reader.ReadByte();
            int edge = reader.ReadInt32(), count = reader.ReadInt16(), surface = reader.ReadInt16(), disp = reader.ReadInt16();
            reader.ReadInt16();
            uint styles = reader.ReadUInt32();
            int offset = reader.ReadInt32();
            reader.ReadSingle();
            var min = new Vector2Int(reader.ReadInt32(), reader.ReadInt32());
            var size = new Vector2Int(reader.ReadInt32(), reader.ReadInt32()) + Vector2Int.one;
            return new Face(plane, back, edge, count, surface, disp, styles, offset, min, size);
        }

        internal Vector3[] Polygon(Face face)
        {
            if (face.EdgeCount < 3 || face.EdgeCount > 4096) return Array.Empty<Vector3>();
            var points = new Vector3[face.EdgeCount];
            for (int i = 0; i < points.Length; i++)
            {
                int edge = Index(surfaceEdges, face.FirstEdge + i);
                var pair = Index(edges, Math.Abs(edge));
                points[i] = Index(Vertices, edge < 0 ? pair.End : pair.Start);
            }
            return points;
        }

        internal int AreaAt(Vector3 point) => leaves[LeafIndex(point)].Area;

        private int DisplacementArea(Face face)
        {
            var points = Polygon(face);
            if (points.Length < 3) return -1;
            var center = Vector3.zero;
            foreach (var point in points) center += point;
            center /= points.Length;
            var normal = Index(Planes, face.Plane).Normal;
            var votes = new Dictionary<int, int>();
            void Probe(Vector3 point)
            {
                foreach (float push in new[] { 4f, -4f, 32f })
                {
                    var leaf = leaves[LeafIndex(point + normal * push)];
                    if (leaf.Area <= 0 || (leaf.Contents & 1) != 0) continue;
                    votes[leaf.Area] = votes.GetValueOrDefault(leaf.Area) + 1;
                }
            }
            Probe(center);
            foreach (var point in points) Probe(Vector3.Lerp(point, center, .1f));
            int best = -1, count = 0;
            foreach (var (area, n) in votes)
                if (n > count) { best = area; count = n; }
            return best;
        }
        // could someone standing here possibly see something over there? vvis spent hours on this, might as well ask it.
        internal bool InPvs(Vector3 worldEye, Vector3 worldTarget)
        {
            if (visibility.Length < 4) return true;
            int from = leaves[LeafIndex(Direction(worldEye) / Units)].Cluster, to = leaves[LeafIndex(Direction(worldTarget) / Units)].Cluster;
            int count = BitConverter.ToInt32(visibility, 0);
            if (from < 0 || to < 0 || from >= count || to >= count || 4 + count * 8L > visibility.Length) return false;
            int at = BitConverter.ToInt32(visibility, 4 + from * 8);
            for (int cluster = 0; cluster < count && at >= 0 && at < visibility.Length;)
            {
                byte bits = visibility[at++];
                if (bits != 0)
                {
                    if (to < cluster + 8) return (bits & (1 << (to - cluster))) != 0;
                    cluster += 8;
                    continue;
                }
                if (at >= visibility.Length) return false;
                cluster += visibility[at++] * 8;
                if (to < cluster) return false;
            }
            return false;
        }

        internal bool InArea(int leaf, int area) => area > 0 && (uint)leaf < leaves.Length && leaves[leaf].Area == area;

        internal bool SolidAt(Vector3 point) => (leaves[LeafIndex(point)].Contents & 1) != 0;

        private int LeafIndex(Vector3 point)
        {
            int index = Models[0].HeadNode;
            for (int iteration = 0; index >= 0 && iteration <= nodes.Length; iteration++)
            {
                var node = Index(nodes, index);
                var plane = Index(Planes, node.Plane);
                index = Vector3.Dot(plane.Normal, point) >= plane.Distance ? node.Front : node.Back;
            }
            Index(leaves, ~index);
            return ~index;
        }

        internal bool SampleAmbient(Vector3 world, Span<Color> colors)
        {
            Vector3 point = Direction(world) / Units;
            int leaf = LeafIndex(point);
            colors.Clear();
            if (ambientIndex == null)
            {
                var cubes = leafCubes ?? legacyAmbient;
                if (cubes == null) return false;
                int offset = leafCubes != null ? leaf * 24 : leaf * 56 + 30;
                if (!SourceGeometry.HasBakedSamples(cubes.AsSpan(offset, 24))) return false;
                for (int side = 0; side < 6; side++) colors[side] = DecodeAmbient(cubes, offset + side * 4);
                return true;
            }
            for (int i = 0; i < 4 && ambientIndex[leaf].Count == 0; i++)
            {
                int other = ambientIndex[leaf].First;
                if (other == leaf || other >= ambientIndex.Length) return false;
                leaf = other;
            }
            var (count, first) = ambientIndex[leaf];
            if (count == 0 || count + first > ambientSamples.Length / 28) return false;
            var bounds = leaves[leaf];
            float weightSum = 0;
            for (int sample = first; sample < first + count; sample++)
            {
                int offset = sample * 28;
                Vector3 fraction = new Vector3(ambientSamples[offset + 24], ambientSamples[offset + 25], ambientSamples[offset + 26]) / 255f;
                Vector3 at = bounds.Min + Vector3.Scale(bounds.Max - bounds.Min, fraction);
                float weight = 1f / (1f + (at - point).sqrMagnitude);
                for (int side = 0; side < 6; side++)
                    colors[side] += DecodeAmbient(ambientSamples, offset + side * 4) * weight;
                weightSum += weight;
            }
            for (int side = 0; side < 6; side++)
                colors[side] /= weightSum;
            return true;
        }

        private static Color DecodeAmbient(byte[] data, int offset)
        {
            float scale = Mathf.Pow(2f, (sbyte)data[offset + 3]);
            return new Color(data[offset] * scale, data[offset + 1] * scale, data[offset + 2] * scale);
        }

        internal IEnumerable<int> ModelBrushes(Model model)
        {
            var found = new HashSet<int>();
            foreach (var leaf in ModelLeaves(model))
                for (int i = 0; i < leaf.BrushCount; i++)
                {
                    int brush = Index(leafBrushes, leaf.FirstBrush + i);
                    if (found.Add(brush)) yield return brush;
                }
        }

        private IEnumerable<Leaf> ModelLeaves(Model model)
        {
            var stack = new Stack<int>();
            var visited = new HashSet<int>();
            stack.Push(model.HeadNode);
            while (stack.Count != 0)
            {
                int index = stack.Pop();
                if (!visited.Add(index)) continue;
                if (index >= 0)
                {
                    var node = Index(nodes, index);
                    stack.Push(node.Front);
                    stack.Push(node.Back);
                    continue;
                }
                yield return Index(leaves, ~index);
            }
        }

        // everything the world itself is solid with. clips are their own thing, see below.
        internal IEnumerable<int> WorldBrushes()
        {
            const int clips = SourceCollision.PlayerClip | SourceCollision.MonsterClip | SourceCollision.Ladder;
            var seen = new HashSet<int>();
            int skyArea = SkyCamera != null ? AreaAt(SkyCamera.Origin) : -1;
            foreach (var leaf in ModelLeaves(Models[0]))
            {
                if (skyArea > 0 && leaf.Area == skyArea) continue;
                for (int i = 0; i < leaf.BrushCount; i++)
                {
                    int index = Index(leafBrushes, leaf.FirstBrush + i);
                    if ((Index(Brushes, index).Contents & clips) == 0 && seen.Add(index)) yield return index;
                }
            }
        }

        // does any bit of this brush side look out at somewhere you could be? the outsides of the map don't.
        internal bool SeesOpenSpace(List<Vector3> polygon, Vector3 normal) => SeesOpenSpace(Models[0].HeadNode, polygon, normal);

        private bool SeesOpenSpace(int index, List<Vector3> polygon, Vector3 normal)
        {
            while (true)
            {
                if (index < 0) return (Index(leaves, ~index).Contents & 1) == 0;
                var node = Index(nodes, index);
                var (facing, distance) = Index(Planes, node.Plane);
                float low = float.PositiveInfinity, high = float.NegativeInfinity;
                foreach (var point in polygon)
                {
                    float height = Vector3.Dot(facing, point) - distance;
                    low = Mathf.Min(low, height);
                    high = Mathf.Max(high, height);
                }
                const float slop = .1f;
                if (low > -slop && high < slop) index = Vector3.Dot(facing, normal) > 0f ? node.Front : node.Back;
                else if (low > -slop) index = node.Front;
                else if (high < slop) index = node.Back;
                else
                {
                    if (SeesOpenSpace(node.Front, Half(1f), normal)) return true;
                    polygon = Half(-1f);
                    index = node.Back;
                }

                List<Vector3> Half(float side)
                {
                    var kept = new List<Vector3>(polygon.Count + 1);
                    for (int i = 0; i < polygon.Count; i++)
                    {
                        Vector3 from = polygon[i], to = polygon[(i + 1) % polygon.Count];
                        float a = (Vector3.Dot(facing, from) - distance) * side, b = (Vector3.Dot(facing, to) - distance) * side;
                        if (a >= 0f) kept.Add(from);
                        if (a >= 0f != b >= 0f) kept.Add(Vector3.LerpUnclamped(from, to, a / (a - b)));
                    }
                    return kept;
                }
            }
        }

        internal IEnumerable<int> ClipBrushes()
        {
            var seen = new HashSet<int>();
            int skyArea = SkyCamera != null ? AreaAt(SkyCamera.Origin) : -1;
            foreach (var leaf in ModelLeaves(Models[0]))
            {
                if (skyArea > 0 && leaf.Area == skyArea) continue;
                for (int i = 0; i < leaf.BrushCount; i++)
                {
                    int index = Index(leafBrushes, leaf.FirstBrush + i);
                    if ((Index(Brushes, index).Contents & (SourceCollision.PlayerClip | SourceCollision.MonsterClip | SourceCollision.Ladder)) != 0 && seen.Add(index)) yield return index;
                }
            }
        }

        private static byte[] DetailLump(BinaryReader file, BinaryReader directory)
        {
            using (directory)
            {
                if (directory.BaseStream.Length < 4) return Array.Empty<byte>();
                int count = directory.ReadInt32();
                for (int i = 0; i < count && directory.BaseStream.Position + 16 <= directory.BaseStream.Length; i++)
                {
                    uint id = directory.ReadUInt32();
                    int flags = directory.ReadUInt16(), version = directory.ReadUInt16();
                    int offset = directory.ReadInt32(), length = directory.ReadInt32();
                    if (id != 0x64707270 || length == 0) continue;
                    if (flags != 0 || version != 4 || length < 12 || offset < 0 || offset > file.BaseStream.Length - length)
                    {
                        Log.Warn($"[source] skipping dodgy detail lump v{version} (flags {flags}, size {length})");
                        break;
                    }
                    file.BaseStream.Position = offset;
                    return file.ReadBytes(length);
                }
                return Array.Empty<byte>();
            }
        }

        private static StaticProp[] ReadProps(BinaryReader file, BinaryReader directory, int skyArea, Leaf[] bspLeaves)
        {
            using (directory)
            {
                if (directory.BaseStream.Length < 4) return Array.Empty<StaticProp>();
                int count = directory.ReadInt32();
                for (int i = 0; i < count; i++)
                {
                    uint name = directory.ReadUInt32();
                    int flags = directory.ReadUInt16(), version = directory.ReadUInt16();
                    int offset = directory.ReadInt32(), length = directory.ReadInt32();
                    if (name != 0x73707270 || flags != 0 || version is < 4 or > 11 || length < 12 ||
                        offset < 0 || offset > file.BaseStream.Length - length) continue;
                    file.BaseStream.Position = offset;
                    int dictCount = file.ReadInt32();
                    if (dictCount < 0 || dictCount > (length - 12) / 128) break;
                    var models = new string[dictCount];
                    for (int m = 0; m < dictCount; m++) models[m] = NameAt(file.ReadBytes(128), 0);
                    int leafCount = file.ReadInt32();
                    if (leafCount < 0 || (long)leafCount * 2 > offset + length - file.BaseStream.Position - 4) break;
                    var skyLeaves = new bool[leafCount];
                    for (int leaf = 0; leaf < leafCount; leaf++)
                    {
                        int id = file.ReadUInt16();
                        skyLeaves[leaf] = skyArea > 0 && id < bspLeaves.Length && bspLeaves[id].Area == skyArea;
                    }
                    int props = file.ReadInt32();
                    long start = file.BaseStream.Position;
                    long available = offset + length - start;
                    if (props <= 0 || available / props < 56) break;
                    long stride = available / props;
                    var result = new List<StaticProp>(props);
                    for (int p = 0; p < props; p++)
                    {
                        file.BaseStream.Position = start + p * stride;
                        var origin = Vector(file);
                        var angles = Vector(file);
                        int model = file.ReadUInt16();
                        int first = file.ReadUInt16(), countForProp = file.ReadUInt16();
                        bool inSky = false;
                        for (int leaf = first; leaf < first + countForProp && leaf < skyLeaves.Length; leaf++)
                            inSky |= skyLeaves[leaf];
                        byte solid = file.ReadByte();
                        byte propFlags = file.ReadByte();
                        int skin = file.ReadInt32();
                        file.ReadBytes(8);
                        var lit = Vector(file);
                        result.Add(new StaticProp(Index(models, model), origin, angles, solid, skin, inSky, (propFlags & 16) != 0, (propFlags & 2) != 0 ? lit : null, p));
                    }
                    return result.ToArray();
                }
                return Array.Empty<StaticProp>();
            }
        }

        internal static Entity[] ReadEntities(string text)
        {
            var tokens = MapKeyValues.Tokenize(text);
            var entities = new List<Entity>();
            for (int i = 0; i < tokens.Count;)
            {
                if (tokens[i++] != "{") throw new InvalidDataException("Expected a Source entity block.");
                var entity = new Entity();
                while (i < tokens.Count && tokens[i] != "}")
                {
                    string key = tokens[i++];
                    if (i >= tokens.Count) throw new InvalidDataException("Unterminated Source entity.");
                    string value = tokens[i++];
                    if ((key.StartsWith("On", StringComparison.OrdinalIgnoreCase) || key.StartsWith("Out", StringComparison.OrdinalIgnoreCase) ||
                        key.Equals("SoundLevel", StringComparison.OrdinalIgnoreCase)) &&
                        (value.Contains(',') || value.Contains('\x1b')) || IsConnection(value))
                        entity.Outputs.Add((key, value));
                    else entity.Keys[key] = value;
                }
                if (i++ >= tokens.Count) throw new InvalidDataException("Unterminated Source entity.");
                entities.Add(entity);
            }
            return entities.ToArray();
        }

        // plenty of outputs do not start with On. PlayerOn, Velocity and Position all went missing over that.
        private static bool IsConnection(string value)
        {
            var parts = value.Split(value.Contains('\x1b') ? '\x1b' : ',');
            return parts.Length >= 5 && parts[0].Trim().Length > 0 && parts[1].Trim() is { Length: > 0 } input && char.IsLetter(input[0]) &&
                float.TryParse(parts[^2], NumberStyles.Float, CultureInfo.InvariantCulture, out _) && int.TryParse(parts[^1], out _);
        }

        internal static T Index<T>(T[] list, int index) => (uint)index < list.Length ? list[index] :
            throw new InvalidDataException($"Invalid Source BSP index {index} in a table of {list.Length} entries.");

        internal static string NameAt(byte[] buffer, int start)
        {
            if ((uint)start >= buffer.Length) return string.Empty;
            int end = Array.IndexOf(buffer, (byte)0, start);
            return Encoding.UTF8.GetString(buffer, start, (end < 0 ? buffer.Length : end) - start);
        }

        internal static Vector3 Vector(BinaryReader input) => new(input.ReadSingle(), input.ReadSingle(), input.ReadSingle());
        private static Vector4 Vector4At(BinaryReader input) => new(input.ReadSingle(), input.ReadSingle(), input.ReadSingle(), input.ReadSingle());
        internal static Vector3 World(Vector3 vector) => GoldSrcBsp.ToWorld(vector);
        internal static Vector3 Direction(Vector3 vector) => new(vector.x, vector.z, vector.y);
    }
}
