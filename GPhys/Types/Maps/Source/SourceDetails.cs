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
using UnityEngine.Rendering;

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourceGeometry
    {
        private Material detailMaterial;

        private sealed class SpriteBatch
        {
            internal readonly List<Vector3> Positions = new(), Normals = new();
            internal readonly List<Vector4> Tangents = new(), Offsets = new();
            internal readonly List<Vector2> Uv = new();
            internal readonly List<Color> Lighting = new();
            internal readonly List<int> Indices = new();
            internal float Padding;

            internal void Add(Vector3 anchor, Quaternion rotation, Vector4 size, Vector4 tex, int orientation, Color light)
            {
                int start = Positions.Count;
                Vector3 right = rotation * Vector3.back;
                Vector3 up = rotation * Vector3.up;
                for (int i = 0; i < 4; i++)
                {
                    bool left = i < 2, top = i == 0 || i == 3;
                    Positions.Add(anchor);
                    Normals.Add(up);
                    Tangents.Add(new Vector4(right.x, right.y, right.z, 1));
                    Vector2 offset = new(left ? size.x : size.z, top ? size.y : size.w);
                    Padding = Mathf.Max(Padding, offset.magnitude);
                    Offsets.Add(new Vector4(offset.x, offset.y, orientation, 0));
                    Uv.Add(new Vector2(left ? tex.x : tex.z, top ? tex.y : tex.w));
                    Lighting.Add(light);
                }
                Indices.Add(start); Indices.Add(start + 1); Indices.Add(start + 2);
                Indices.Add(start); Indices.Add(start + 2); Indices.Add(start + 3);
            }
        }

        private void BuildDetails(int skyArea)
        {
            var data = bsp.Details;
            if (data.Length < 12) return;
            using var file = new BinaryReader(new MemoryStream(data, false));
            int Count(int stride)
            {
                int count = file.ReadInt32();
                if (count < 0 || count > (file.BaseStream.Length - file.BaseStream.Position) / stride)
                    throw new InvalidDataException("bad detail dictionary or instance count");
                return count;
            }
            Vector3 Vector() => new(file.ReadSingle(), file.ReadSingle(), file.ReadSingle());
            Vector4 Rect() => new(file.ReadSingle(), file.ReadSingle(), file.ReadSingle(), file.ReadSingle());
            try
            {
                var models = new string[Count(128)];
                for (int i = 0; i < models.Length; i++)
                {
                    var name = Encoding.ASCII.GetString(file.ReadBytes(128));
                    int end = name.IndexOf('\0');
                    models[i] = end < 0 ? name : name.Substring(0, end);
                }
                var sprites = new (Vector4 Size, Vector4 Uv)[Count(32)];
                for (int i = 0; i < sprites.Length; i++) sprites[i] = (Rect(), Rect());
                int count = Count(52);
                if (count == 0) return;
                var batches = new Dictionary<(bool Sky, Vector3Int Cell), SpriteBatch>();
                for (int i = 0; i < count; i++)
                {
                    int at = (int)file.BaseStream.Position;
                    var origin = Vector();
                    var angles = Vector();
                    int index = file.ReadUInt16();
                    bool sky = SkyRoot && bsp.InArea(file.ReadUInt16(), skyArea);
                    var light = DecodeLight(data, at + 28);
                    int orientation = data[at + 40], type = data[at + 44];
                    float scale = BitConverter.ToSingle(data, at + 48);
                    file.BaseStream.Position = at + 52;
                    if (type == 0)
                    {
                        if (index >= models.Length) continue;
                        var obj = props.Spawn(models[index], 0, sky ? SkyRoot.transform : Root.transform, origin, angles, false);
                        if (obj) obj.name = "detail model " + i;
                        continue;
                    }
                    if (index >= sprites.Length || type > 3 || !(scale > 0f && scale < 1024f)) continue;
                    var key = (sky, Vector3Int.FloorToInt(origin / 512f));
                    if (!batches.TryGetValue(key, out var batch)) batches.Add(key, batch = new SpriteBatch());
                    var (size, uv) = sprites[index];
                    if ((i & 1) == 0) (uv.x, uv.z) = (uv.z, uv.x);
                    size *= scale * SourceBsp.Units;
                    var rotation = SourcePropModels.Rotation(angles);
                    // hl2 bends shaped grass around actors. these cards keep their authored orientation.
                    int planes = type == 2 ? 2 : type == 3 ? 3 : 1;
                    for (int face = 0; face < planes; face++)
                        batch.Add(SourceBsp.World(origin), rotation * Quaternion.Euler(0, face * (type == 2 ? 90f : 120f), 0),
                            size, uv, type == 1 ? orientation : 0, light);
                }
                if (batches.Count == 0) return;
                var nameOfSheet = bsp.Entities.FirstOrDefault(e => e.Kind == "worldspawn")?.Keys.Get("detailmaterial");
                if (string.IsNullOrEmpty(nameOfSheet)) nameOfSheet = "detail/detailsprites";
                var sheet = content.Material(nameOfSheet).Texture;
                var detailShader = SourceHdr.LoadDetailShader();
                if (!sheet || !detailShader)
                {
                    Log.Warn($"[source] no detail shader or sprite sheet for {nameOfSheet}");
                    return;
                }
                detailMaterial = Own(new Material(detailShader) { name = nameOfSheet });
                detailMaterial.SetTexture("_BaseMap", sheet);
                float far = 1200f * SourceBsp.Units, fade = 800f * SourceBsp.Units;
                detailMaterial.SetVector("_DetailDistances", new Vector4(fade * fade, far * far, 0, 0));
                fog.Configure(detailMaterial);
                foreach (var (key, batch) in batches)
                {
                    var obj = new GameObject("detail sprites " + key.Cell);
                    obj.transform.SetParent(key.Sky ? SkyRoot.transform : Root.transform, false);
                    var mesh = Own(new Mesh { name = obj.name, indexFormat = IndexFormat.UInt32 });
                    mesh.SetVertices(batch.Positions);
                    mesh.SetNormals(batch.Normals);
                    mesh.SetTangents(batch.Tangents);
                    mesh.SetColors(batch.Lighting);
                    mesh.SetUVs(0, batch.Uv);
                    mesh.SetUVs(1, batch.Offsets);
                    mesh.SetTriangles(batch.Indices, 0);
                    var bounds = mesh.bounds;
                    bounds.Expand(batch.Padding * 2);
                    mesh.bounds = bounds;
                    obj.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var renderer = obj.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial = detailMaterial;
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    if (key.Sky) IncludeInSky(renderer);
                }
            }
            catch (IOException error) { Log.Warn($"[source] couldn't load detail props: {error.Message}"); }
        }
    }
}
