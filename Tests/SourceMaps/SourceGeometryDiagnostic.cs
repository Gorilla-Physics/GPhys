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
using System.Reflection;
using GPhys.Types.Maps.Source;
using UnityEngine;

internal static class SourceGeometryDiagnostic
{
    private static Vector3Int Point(Vector3 p) => Vector3Int.RoundToInt(p * 1000f);

    internal static void Compare(string path, SourceBsp bsp, SourceGeometry geometry, string output)
    {
        string map = Path.GetFileNameWithoutExtension(path);
        string file = Path.Combine(output, map + "-geometry.tsv");
        using var log = new StreamWriter(file);
        log.WriteLine("category\tindex\titem\treason");
        var counts = new Dictionary<string, (int Built, int Total)>();
        void Record(string kind, int id, string item, string reason)
        {
            counts.TryGetValue(kind, out var count);
            counts[kind] = (count.Built + (reason == null ? 1 : 0), count.Total + 1);
            if (reason != null) log.WriteLine($"{kind}\t{id}\t{item}\t{reason}");
        }

        var root = geometry.Root.transform;
        var filters = root.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh &&
            f.TryGetComponent<MeshRenderer>(out var r) && r.enabled && f.sharedMesh.vertexCount != 0).ToArray();
        var content = (SourceContent)typeof(SourceGeometry).GetField("content",
            BindingFlags.NonPublic | BindingFlags.Instance).GetValue(geometry);
        var world = bsp.Models[0];
        var points = new HashSet<Vector3Int>();
        var triangles = new HashSet<(Vector3Int, Vector3Int, Vector3Int)>();
        var worldRoot = root.Find("World geometry");
        foreach (var filter in filters.Where(f => f.transform == worldRoot || f.gameObject == geometry.SkyRoot))
        {
            var mesh = filter.sharedMesh;
            var vertices = mesh.vertices;
            var indices = mesh.triangles;
            for (int i = 0; i < indices.Length; i += 3)
            {
                var a = Point(vertices[indices[i]]);
                var b = Point(vertices[indices[i + 1]]);
                var c = Point(vertices[indices[i + 2]]);
                points.Add(a);
                points.Add(b);
                points.Add(c);
                triangles.Add((a, b, c));
            }
        }

        var seen = new HashSet<int>();
        for (int i = world.FirstFace; i < world.FirstFace + world.FaceCount; i++)
        {
            var face = bsp.Faces[i];
            string reason = null, name = "";
            var polygon = bsp.Polygon(face);
            if (face.Surface < 0) reason = "no texinfo";
            else
            {
                var surface = bsp.Surfaces[face.Surface];
                name = bsp.Materials[surface.Material].Name;
                if (!SourceGeometry.IsVisibleFace(surface.Flags, name)) reason = $"excluded flags 0x{surface.Flags:x} or tool material";
                else if (polygon.Length < 3) reason = "degenerate polygon";
                else if (face.Displacement < 0)
                {
                    int drawable = 0;
                    var a = SourceBsp.World(polygon[0]);
                    for (int j = 1; j + 1 < polygon.Length; j++)
                    {
                        var b = SourceBsp.World(polygon[j]);
                        var c = SourceBsp.World(polygon[j + 1]);
                        if (Vector3.Cross(b - a, c - a).sqrMagnitude < 1e-14f) continue;
                        drawable++;
                        if (!triangles.Contains((Point(a), Point(b), Point(c))) && !triangles.Contains((Point(a), Point(c), Point(b))))
                            reason = "missing triangle " + j;
                    }
                    if (drawable == 0) reason = "zero-area face";
                }
            }
            if (face.Displacement >= 0)
            {
                int index = face.Displacement;
                seen.Add(index);
                var d = bsp.Displacements[index];
                int side = (1 << d.Power) + 1;
                if (d.Power < 2 || d.Power > 4 || polygon.Length != 4) reason = "unsupported power or non-quad";
                else if (d.Vertex < 0 || d.Vertex + side * side > bsp.DisplacementVertices.Length) reason = "bad displacement vertex range";
                else if (reason == null)
                {
                    var v = bsp.DisplacementVertices[d.Vertex];
                    var corner = polygon.OrderBy(p => (p - d.Start).sqrMagnitude).First();
                    if (!points.Contains(Point(SourceBsp.World(corner + v.Direction * v.Distance))))
                        reason = "raised corner missing";
                }
                Record("displacements", index, name, reason);
            }
            Record("world", i, name, reason);
        }
        for (int i = 0; i < bsp.Displacements.Length; i++)
            if (!seen.Contains(i)) Record("displacements", i, "", "no world face references this displacement");

        var owners = bsp.Entities.GroupBy(e => e.Keys.Get("model")).ToDictionary(g => g.Key, g => g.First());
        for (int i = 1; i < bsp.Models.Length; i++)
        {
            owners.TryGetValue("*" + i, out var entity);
            string kind = entity?.Kind ?? "unreferenced";
            geometry.Brushes.TryGetValue(i, out var brush);
            string reason = null;
            if (!brush) reason = entity == null ? "no entity reference" : "excluded tool entity";
            else if (!brush.TryGetComponent<MeshFilter>(out var f) || !f.sharedMesh || f.sharedMesh.triangles.Length == 0)
                reason = kind.StartsWith("trigger_") ? "trigger volume" : entity?.Keys.Number("rendermode") == 10 ?
                    "rendermode 10" : bsp.Models[i].FaceCount == 0 ? "no faces in model" : "hidden or no drawable faces";
            Record("brushes", i, kind, reason);
        }

        var props = filters.Where(f => !geometry.Props.ContainsValue(f.gameObject))
            .GroupBy(f => (f.name.ToLowerInvariant(), Point(f.transform.localPosition))).ToDictionary(g => g.Key, g => g.Count());
        var missing = new Dictionary<string, string>();
        for (int i = 0; i < bsp.Props.Length; i++)
        {
            var prop = bsp.Props[i];
            var key = (Path.GetFileNameWithoutExtension(prop.Model).ToLowerInvariant(), Point(SourceBsp.World(prop.Origin)));
            string reason = null;
            if (props.TryGetValue(key, out int left) && left > 0) props[key]--;
            else if (!missing.TryGetValue(prop.Model, out reason)) missing[prop.Model] = reason = PropFailure(content, prop.Model);
            Record("static props", i, prop.Model, reason);
        }

        using var reader = new BinaryReader(File.OpenRead(path));
        (int offset, int size) Lump(int index)
        {
            reader.BaseStream.Position = 8 + 16 * index;
            return (reader.ReadInt32(), reader.ReadInt32());
        }
        var overlays = filters.Select(f => f.name).ToHashSet();
        foreach (var (id, stride) in new[] { (45, 352), (50, 1120) })
        {
            var (offset, length) = Lump(id);
            if (length % stride != 0) throw new InvalidDataException($"bad overlay lump {id}");
            for (int i = 0; i < length / stride; i++)
            {
                reader.BaseStream.Position = offset + stride * i + 4;
                int surface = reader.ReadInt16(), faces = reader.ReadUInt16() & 0x3fff;
                var name = surface < 0 ? "" : bsp.Materials[bsp.Surfaces[surface].Material].Name;
                Record(id == 45 ? "overlays" : "water overlays", i, name, overlays.Contains($"overlay {id}:{i}") ? null :
                    faces == 0 ? "no receiver" : surface < 0 ? "no texinfo" : "no projected mesh");
            }
        }
        var (directory, size) = Lump(35);
        reader.BaseStream.Position = directory;
        int entries = size >= 4 ? reader.ReadInt32() : 0;
        for (int i = 0; i < entries; i++)
        {
            reader.BaseStream.Position = directory + 4 + i * 16;
            if (reader.ReadUInt32() != 0x64707270) continue;
            int flags = reader.ReadUInt16(), version = reader.ReadUInt16(), offset = reader.ReadInt32(), bytes = reader.ReadInt32();
            if (bytes == 0) break;
            if (version != 4 || flags != 0) throw new InvalidDataException($"detail lump {version} flags {flags}");
            reader.BaseStream.Position = offset;
            int models = reader.ReadInt32();
            reader.BaseStream.Position += models * 128;
            int sprites = reader.ReadInt32();
            reader.BaseStream.Position += sprites * 32;
            int count = reader.ReadInt32();
            var start = reader.BaseStream.Position;
            var detail = filters.Where(f => f.name.StartsWith("detail sprites ")).SelectMany(f => f.sharedMesh.vertices)
                .Select(Point).ToHashSet();
            for (int j = 0; j < count; j++)
            {
                reader.BaseStream.Position = start + j * 52;
                var origin = SourceBsp.World(new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()));
                reader.BaseStream.Position += 12;
                int index = reader.ReadUInt16();
                reader.BaseStream.Position = start + j * 52 + 44;
                int type = reader.ReadByte();
                bool built = type == 0 ? overlays.Contains("detail model " + j) : detail.Contains(Point(origin));
                Record("details", j, $"type {type}, index {index}", built ? null :
                    index >= (type == 0 ? models : sprites) ? "invalid dictionary index" : type == 0 ? "model missing" : "no sprite batch at origin");
            }
        }
        if (counts.TryGetValue("details", out var builtDetails) && builtDetails.Total > 0)
        {
            var batches = filters.Where(f => f.name.StartsWith("detail sprites ")).ToArray();
            if (batches.Any(f => f.sharedMesh.vertexCount % 4 != 0 || !f.GetComponent<Renderer>().sharedMaterial.shader.isSupported ||
                !f.GetComponent<Renderer>().sharedMaterial.GetTexture("_BaseMap") || f.GetComponent<Collider>()))
                throw new InvalidDataException("broken detail sprite material, batch or collider on " + map);
        }
        Debug.Log($"Source geometry diagnostic {map} built/total: " +
            string.Join(", ", counts.Select(p => $"{p.Key} {p.Value.Built}/{p.Value.Total}")) + " -> " + file);
        if (counts.TryGetValue("details", out var details) && details.Built != details.Total)
            throw new InvalidDataException($"missing detail objects on {map}, see {file}");
        if (counts.TryGetValue("overlays", out var decals) && decals.Built == 0)
            throw new InvalidDataException($"no projected overlays on {map}, see {file}");
    }

    private static string PropFailure(SourceContent content, string name)
    {
        var mdl = content.Read(name);
        if (mdl == null || mdl.Length < 12) return "missing or truncated mdl";
        int version = BitConverter.ToInt32(mdl, 4);
        if (version < 44 || version > 49) return $"unsupported mdl {version}";
        var stem = name.Substring(0, name.Length - 4);
        var vvd = content.Read(stem + ".vvd");
        var vtx = content.Read(stem + ".dx90.vtx") ?? content.Read(stem + ".vtx");
        if (vvd == null || vtx == null) return vvd == null ? "missing vvd" : "missing vtx";
        if (vvd.Length < 64 || vtx.Length < 36) return "truncated vertex data";
        if (BitConverter.ToInt32(mdl, 8) != BitConverter.ToInt32(vvd, 8) ||
            BitConverter.ToInt32(mdl, 8) != BitConverter.ToInt32(vtx, 16)) return "model checksum mismatch";
        return BitConverter.ToInt32(vvd, 16) < 1 ? "no LOD0 vertices" : "no matching rendered model after parsing";
    }
}
