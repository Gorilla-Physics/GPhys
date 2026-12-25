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
using UnityEngine;
using UnityEngine.Rendering;

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourcePropModels
    {
        private readonly SourceContent content;
        private readonly SourceGeometry geometry;
        private readonly Dictionary<(string Model, int Skin, bool Sky), (Mesh Mesh, Material[] Materials)> cache = new();
        internal int Loaded { get; private set; }

        internal SourcePropModels(SourceContent content, SourceGeometry geometry)
        {
            this.content = content;
            this.geometry = geometry;
        }

        internal GameObject Spawn(string name, int skin, Transform parent, Vector3 origin, Vector3 angles, bool solid,
            int solidType = SolidPhysics, bool boxFallback = false, bool dead = false, SourceBsp.StaticProp? baked = null)
        {
            name = SourceContent.Normalize(name);
            if (!name.EndsWith(".mdl")) return null;
            bool sky = parent == geometry.SkyRoot?.transform;
            if (!sky && !dead && skin == 0 && name == "models/humans/group01/male_01.mdl")
            {
                var citizen = Choreo.ChoreoAssets.Male01(parent);
                if (citizen)
                {
                    citizen.transform.SetLocalPositionAndRotation(SourceBsp.World(origin),
                        Rotation(angles) * Quaternion.Euler(0, 180, 0));
                    if (solid)
                    {
                        var box = citizen.AddComponent<BoxCollider>();
                        box.center = Vector3.up * .684f;
                        box.size = new Vector3(.61f, 1.368f, .61f);
                    }
                    return citizen;
                }
            }
            var model = Load(name, skin, sky);
            if (!model.Mesh) return null;

            var obj = new GameObject(Path.GetFileNameWithoutExtension(name));
            obj.transform.SetParent(parent, false);
            obj.transform.SetLocalPositionAndRotation(SourceBsp.World(origin), Rotation(angles));
            obj.AddComponent<MeshFilter>().sharedMesh = model.Mesh;
            var renderer = obj.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = model.Materials;
            // models say themselves where their light gets measured, unless the mapper disagreed.
            Vector3 lit = baked?.LightingOrigin is { } chosen ? SourceBsp.World(chosen) : SourceBsp.World(origin) + Rotation(angles) *
                (headers.TryGetValue(name, out var header) ? SourceBsp.World(header.Lit) : model.Mesh.bounds.center);
            geometry.Ambient.Track(renderer, lit, baked != null || sky, baked is { } prop && BakedLight(renderer, model.Mesh, name, prop.Index), sky: sky);
            if (sky) geometry.IncludeInSky(renderer);
            if (solid) AddCollision(obj, name, model.Mesh, solidType, boxFallback);
            return obj;
        }

        internal void SetSkin(GameObject obj, string name, int skin) => SetModel(obj, SourceContent.Normalize(name), skin);

        internal void SetModel(GameObject obj, string name, int skin)
        {
            if (obj.TryGetComponent<SourceRig>(out _)) { Rig(obj, name, skin); return; }
            if (!obj.TryGetComponent<MeshFilter>(out var filter) || !obj.TryGetComponent<MeshRenderer>(out var renderer)) return;
            var model = Load(SourceContent.Normalize(name), skin, geometry.SkyRoot && obj.transform.IsChildOf(geometry.SkyRoot.transform));
            if (!model.Mesh) return;
            filter.sharedMesh = model.Mesh;
            renderer.sharedMaterials = model.Materials;
            if (obj.TryGetComponent<BoxCollider>(out var box))
            {
                box.center = model.Mesh.bounds.center;
                box.size = model.Mesh.bounds.size;
            }
        }

        private (Mesh Mesh, Material[] Materials) Load(string name, int skin, bool sky)
        {
            if (cache.TryGetValue((name, skin, sky), out var model)) return model;
            try { model = Read(name, skin, sky); }
            catch (Exception error) when (error is IOException or ArgumentException or IndexOutOfRangeException)
            {
                Log.Warn($"[Source] Could not read prop {name}: {error.Message}");
            }
            cache.Add((name, skin, sky), model);
            if (model.Mesh) Loaded++;
            return model;
        }

        internal static Quaternion Rotation(Vector3 angles) =>
            Quaternion.AngleAxis(-angles.y, Vector3.up) *
            Quaternion.AngleAxis(-angles.x, Vector3.forward) * Quaternion.AngleAxis(-angles.z, Vector3.right);

        private (Mesh Mesh, Material[] Materials) Read(string name, int skin, bool sky, List<BoneWeight> weights = null)
        {
            string stem = name.Substring(0, name.Length - 4);
            var mdl = content.Read(name);
            var vvd = content.Read(stem + ".vvd");
            var vtx = content.Read(stem + ".dx90.vtx") ?? content.Read(stem + ".vtx");
            if (mdl == null || vvd == null || vtx == null || Int(mdl, 0) != 0x54534449 ||
                Int(mdl, 4) is < 44 or > 49 || Int(vvd, 0) != 0x56534449 ||
                Int(vvd, 8) != Int(mdl, 8) || Int(vtx, 16) != Int(mdl, 8) || Int(vtx, 0) != 7) return default;

            int vertexOffset = Int(vvd, 56), vertexCount = Int(vvd, 16);
            if (vertexCount < 1 || vertexCount > 1000000 ||
                vertexOffset < 0 || vertexOffset > vvd.Length - vertexCount * 48) return default;
            var vertexIndices = new List<int>(vertexCount);
            int fixups = Int(vvd, 48), fixupOffset = Int(vvd, 52);
            if (fixups == 0)
                for (int i = 0; i < vertexCount; i++) vertexIndices.Add(i);
            else
                for (int i = 0; i < fixups; i++)
                {
                    int index = Int(vvd, fixupOffset + i * 12 + 4);
                    int count = Int(vvd, fixupOffset + i * 12 + 8);
                    if (count < 0 || count > vertexCount - vertexIndices.Count || index < 0 || index > vertexCount - count) return default;
                    for (int j = 0; j < count; j++) vertexIndices.Add(index + j);
                }
            headers[name] = (Int(mdl, 8), Vector(mdl, 92));
            int bodyParts = Math.Min(Int(mdl, 232), Int(vtx, 28));
            var pose = weights != null ? null : ReadIdlePose(mdl) ?? DecodeIdlePose(name, mdl);
            int skinRefs = Int(mdl, 220), familyCount = Int(mdl, 224);
            int skinTable = Int(mdl, 228) + Math.Clamp(skin, 0, Math.Max(0, familyCount - 1)) * skinRefs * 2;
            var points = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var groups = new Dictionary<int, List<int>>();
            for (int partIndex = 0; partIndex < bodyParts; partIndex++)
            {
                int studioBody = Int(mdl, 236) + partIndex * 16;
                int optimBody = Int(vtx, 32) + partIndex * 8;
                if (Int(mdl, studioBody + 4) == 0 || Int(vtx, optimBody) == 0) continue;
                int studioModel = studioBody + Int(mdl, studioBody + 12);
                int optimModel = optimBody + Int(vtx, optimBody + 4);
                if (Int(vtx, optimModel) == 0) continue;
                int lod = optimModel + Int(vtx, optimModel + 4);
                int meshCount = Math.Min(Int(vtx, lod), Int(mdl, studioModel + 72));
                int modelVertex = Int(mdl, studioModel + 84) / 48;
                for (int meshIndex = 0; meshIndex < meshCount; meshIndex++)
                {
                    int studioMesh = studioModel + Int(mdl, studioModel + 76) + meshIndex * 116;
                    int optimMesh = lod + Int(vtx, lod + 4) + meshIndex * 9;
                    int material = Int(mdl, studioMesh);
                    if ((uint)material < skinRefs && familyCount > 0) material = Short(mdl, skinTable + 2 * material);
                    if (!groups.TryGetValue(material, out var triangles)) groups.Add(material, triangles = new List<int>());
                    int firstVertex = modelVertex + Int(mdl, studioMesh + 12);
                    int groupCount = Int(vtx, optimMesh), groupStart = optimMesh + Int(vtx, optimMesh + 4);
                    for (int groupIndex = 0; groupIndex < groupCount; groupIndex++)
                    {
                        int group = groupStart + groupIndex * 25;
                        int verts = Int(vtx, group);
                        int vertexStart = group + Int(vtx, group + 4);
                        if (verts < 0 || verts > vertexCount) return default;
                        int first = points.Count;
                        for (int v = 0; v < verts; v++)
                        {
                            int original = firstVertex + Short(vtx, vertexStart + v * 9 + 4);
                            int pos = vertexOffset + vertexIndices[original] * 48;
                            var point = Vector(vvd, pos + 16);
                            var normal = Vector(vvd, pos + 28);
                            if (weights != null) weights.Add(Weights(vvd, pos));
                            else if (pose != null) ApplyPose(pose, vvd, pos, ref point, ref normal);
                            points.Add(SourceBsp.World(point));
                            normals.Add(SourceBsp.Direction(normal));
                            uvs.Add(new Vector2(Float(vvd, pos + 40), Float(vvd, pos + 44)));
                        }
                        int indexStart = group + Int(vtx, group + 12);
                        int stripStart = group + Int(vtx, group + 20);
                        int strips = Int(vtx, group + 16);
                        for (int stripIndex = 0; stripIndex < strips; stripIndex++)
                        {
                            int strip = stripStart + stripIndex * 27;
                            int count = Int(vtx, strip), begin = Int(vtx, strip + 4);
                            if ((vtx[strip + 18] & 1) != 0)
                                for (int i = 0; i + 2 < count; i += 3) Triangle(i, i + 1, i + 2);
                            else
                                for (int i = 0; i + 2 < count; i++) Triangle(i, i + 1 + (i & 1), i + 2 - (i & 1));

                            void Triangle(int a, int b, int c)
                            {
                                a = first + Short(vtx, indexStart + (begin + a) * 2);
                                b = first + Short(vtx, indexStart + (begin + b) * 2);
                                c = first + Short(vtx, indexStart + (begin + c) * 2);
                                if (a == b || a == c || b == c || a >= points.Count || b >= points.Count || c >= points.Count) return;
                                if (Vector3.Dot(Vector3.Cross(points[b] - points[a], points[c] - points[a]), normals[a] + normals[b] + normals[c]) < 0f)
                                    (b, c) = (c, b);
                                triangles.Add(a); triangles.Add(b); triangles.Add(c);
                            }
                        }
                    }
                }
            }
            var slots = groups.Where(item => item.Value.Count != 0).ToArray();
            if (slots.Length == 0) return default;
            var mesh = geometry.Own(new Mesh { indexFormat = IndexFormat.UInt32, name = name });
            mesh.SetVertices(points);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = slots.Length;
            var materials = new Material[slots.Length];
            for (int i = 0; i < slots.Length; i++)
            {
                mesh.SetTriangles(slots[i].Value, i, false);
                int texture = slots[i].Key;
                string path = string.Empty;
                if ((uint)texture < Int(mdl, 204))
                {
                    int table = Int(mdl, 208) + texture * 64;
                    string material = SourceBsp.NameAt(mdl, table + Int(mdl, table));
                    int dirs = Int(mdl, 212);
                    for (int d = 0; d < dirs; d++)
                    {
                        string dir = SourceBsp.NameAt(mdl, Int(mdl, Int(mdl, 216) + d * 4));
                        string candidate = SourceContent.Normalize(dir.TrimEnd('/', '\\') + "/" + material);
                        path = candidate;
                        if (content.Read("materials/" + candidate + ".vmt") != null) break;
                    }
                }
                materials[i] = geometry.SurfaceMaterial(path, -1, sky: sky);
            }
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return (mesh, materials);
        }

        private static int Int(byte[] data, int offset) => BitConverter.ToInt32(data, offset);
        private static int Short(byte[] data, int offset) => BitConverter.ToUInt16(data, offset);
        private static float Float(byte[] data, int offset) => BitConverter.ToSingle(data, offset);
        private static Vector3 Vector(byte[] data, int offset) => new(Float(data, offset), Float(data, offset + 4), Float(data, offset + 8));
    }
}
