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
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace GPhys.Types.Maps.GoldSrc
{
    internal sealed class GoldSrcGlassShards
    {
        internal readonly Mesh[] Meshes;
        internal readonly Texture2D Texture;

        private GoldSrcGlassShards(Mesh[] meshes, Texture2D texture) => (Meshes, Texture) = (meshes, texture);

        internal static GoldSrcGlassShards Read(string path, List<Object> owned)
        {
            using var reader = new BinaryReader(File.OpenRead(path));
            if (reader.ReadUInt32() != 0x54534449 || reader.ReadInt32() != 10)
                throw new InvalidDataException("Expected a GoldSrc studio model.");
            int textureHeader = ReadInt(184);
            int body = ReadInt(208);
            int count = ReadInt(body + 64), models = ReadInt(body + 72);
            int width = ReadInt(textureHeader + 68), height = ReadInt(textureHeader + 72), offset = ReadInt(textureHeader + 76);
            if (ReadInt(180) != 1 || count is < 1 or > 32 || width is < 1 or > 512 || height is < 1 or > 512)
                throw new InvalidDataException("Unexpected glass shard model layout.");
            Seek(offset, width * height + 768);
            var texels = reader.ReadBytes(width * height);
            var palette = reader.ReadBytes(768);
            var pixels = new Color32[texels.Length];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    int index = texels[y * width + x] * 3;
                    pixels[(height - y - 1) * width + x] = new Color32(palette[index], palette[index + 1], palette[index + 2], 255);
                }
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { name = "GoldSrc glass shards" };
            owned.Add(texture);
            texture.SetPixelData(pixels, 0);
            texture.Apply(false, true);

            var meshes = new List<Mesh>(count);
            for (int i = 0; i < count; i++)
            {
                int model = models + i * 112;
                int numMeshes = ReadInt(model + 72), meshOffset = ReadInt(model + 76);
                int numVertices = ReadInt(model + 80), vertexOffset = ReadInt(model + 88);
                if (numMeshes == 0 && numVertices == 0) continue;
                if (numMeshes != 1 || numVertices is < 3 or > 512)
                    throw new InvalidDataException("Unexpected glass shard mesh layout.");
                int commands = ReadInt(meshOffset + 4);
                Seek(vertexOffset, numVertices * 12);
                var source = new Vector3[numVertices];
                for (int v = 0; v < numVertices; v++)
                    source[v] = GoldSrcBsp.ToWorld(new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()));
                Seek(commands, 2);
                var vertices = new List<Vector3>();
                var uv = new List<Vector2>();
                var triangles = new List<int>();
                for (int strip = reader.ReadInt16(); strip != 0; strip = reader.ReadInt16())
                {
                    int len = Math.Abs(strip), first = vertices.Count;
                    if (len is < 3 or > 512 || first + len > 4096) throw new InvalidDataException("Invalid glass triangle commands.");
                    for (int v = 0; v < len; v++)
                    {
                        int vertex = reader.ReadUInt16();
                        reader.ReadInt16();
                        if (vertex >= source.Length) throw new InvalidDataException("Invalid glass vertex index.");
                        vertices.Add(source[vertex]);
                        uv.Add(new Vector2((float)reader.ReadInt16() / width, 1f - (float)reader.ReadInt16() / height));
                        if (v < 2) continue;
                        int a = first + (strip < 0 ? 0 : v - 2), b = first + v - 1, c = first + v;
                        if (strip > 0 && (v & 1) != 0) (a, b) = (b, a);
                        triangles.Add(a); triangles.Add(c); triangles.Add(b);
                    }
                }
                var mesh = new Mesh { name = "GoldSrc glass shard " + (i + 1) };
                meshes.Add(mesh);
                owned.Add(mesh);
                mesh.SetVertices(vertices);
                mesh.SetUVs(0, uv);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateNormals();
            }
            if (meshes.Count == 0) throw new InvalidDataException("The GoldSrc glass model has no visible shards.");
            return new GoldSrcGlassShards(meshes.ToArray(), texture);

            int ReadInt(int position) { Seek(position, 4); return reader.ReadInt32(); }
            void Seek(int position, int length)
            {
                if (position < 0 || (long)position + length > reader.BaseStream.Length)
                    throw new InvalidDataException("Truncated GoldSrc glass model.");
                reader.BaseStream.Position = position;
            }
        }

        internal void Emit(Transform map, Bounds bounds, Vector3 launch, Material material)
        {
            var burst = new GameObject("GoldSrc glass break");
            burst.transform.SetParent(map, false);
            burst.transform.position = bounds.center;
            int count = Mathf.Clamp(Mathf.CeilToInt(bounds.size.x + bounds.size.y + bounds.size.z) * 5, 8, 48);
            for (int first = 0; first < Meshes.Length; first += 4)
            {
                var variants = new Mesh[Mathf.Min(4, Meshes.Length - first)];
                Array.Copy(Meshes, first, variants, 0, variants.Length);
                var emitter = new GameObject("Glass shard emitter");
                emitter.transform.SetParent(burst.transform, false);
                EmitGroup(emitter, variants, bounds, launch, material,
                    (first + variants.Length) * count / Meshes.Length - first * count / Meshes.Length);
            }
            Object.Destroy(burst, 2.8f);
        }

        private static void EmitGroup(GameObject emitter, Mesh[] meshes, Bounds bounds, Vector3 launch, Material material, int count)
        {
            var particles = emitter.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = .1f;
            main.startLifetime = 2.5f;
            main.startSize = 1f;
            main.startRotation3D = true;
            main.gravityModifier = 1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 48;
            main.stopAction = ParticleSystemStopAction.Destroy;
            var emission = particles.emission;
            emission.enabled = false;
            var shape = particles.shape;
            shape.enabled = false;
            var collision = particles.collision;
            collision.enabled = true;
            collision.type = ParticleSystemCollisionType.World;
            collision.enableDynamicColliders = false;
            collision.bounce = 0f;
            collision.dampen = .8f;
            collision.radiusScale = .35f;
            var renderer = particles.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.SetMeshes(meshes);
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            particles.Play();
            for (int i = 0; i < count; i++)
                particles.Emit(new ParticleSystem.EmitParams
                {
                    position = bounds.center + Vector3.Scale(Random.insideUnitSphere, bounds.extents),
                    velocity = launch + Random.insideUnitSphere * .6f,
                    rotation3D = Random.rotation.eulerAngles
                }, 1);
        }
    }
}
