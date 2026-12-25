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

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourceGeometry
    {
        private readonly Dictionary<int, List<Overlay>> receivers = new();

        private sealed class Overlay
        {
            internal string Name, Material;
            internal int Order;
            internal Vector3 Origin, U, V;
            internal Vector2 TextureU, TextureV;
            internal readonly Vector2[] Quad = new Vector2[4];
            internal float Sign, Near, Far;
            internal readonly List<Vector3> Positions = new();
            internal readonly List<Vector2> Uv = new(), Luxels = new();
            internal readonly Dictionary<int, List<int>> Pages = new();
            private readonly Vertex[] first = new Vertex[10], second = new Vertex[10];

            private struct Vertex
            {
                internal Vector3 Position;
                internal Vector2 Light, Plane;
            }

            private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

            private Vertex Project(Vector3 point, Vector2 light)
            {
                var delta = (point - Origin) / SourceBsp.Units;
                return new Vertex { Position = point, Light = light, Plane = new Vector2(Vector3.Dot(U, delta), Vector3.Dot(V, delta)) };
            }

            private Vector2 Texcoord(Vector2 point)
            {
                Vector2 du = Quad[3] - Quad[0], dv = Quad[1] - Quad[0], twist = Quad[2] - Quad[1] - du;
                float s = .5f, t = .5f;
                for (int i = 0; i < 6; i++)
                {
                    var error = point - (Quad[0] + du * s + dv * t + twist * (s * t));
                    var a = du + twist * t;
                    var b = dv + twist * s;
                    float det = Cross(a, b);
                    if (Mathf.Abs(det) < .00001f) break;
                    s += Cross(error, b) / det;
                    t += Cross(a, error) / det;
                    if (error.sqrMagnitude < .000001f) break;
                }
                return new Vector2(Mathf.Lerp(TextureU.x, TextureU.y, s), Mathf.Lerp(TextureV.x, TextureV.y, t));
            }

            internal void Clip(int a, int b, int c, List<Vector3> positions, List<Vector2> light, int page)
            {
                first[0] = Project(positions[a], light[a]);
                first[1] = Project(positions[b], light[b]);
                first[2] = Project(positions[c], light[c]);
                int count = 3;
                var input = first;
                var output = second;
                for (int i = 0; i < 4; i++)
                {
                    int n = 0;
                    var start = Quad[i];
                    var edge = Quad[(i + 1) % 4] - start;
                    var prev = input[count - 1];
                    float from = Sign * Cross(edge, prev.Plane - start);
                    for (int j = 0; j < count; j++)
                    {
                        var next = input[j];
                        float to = Sign * Cross(edge, next.Plane - start);
                        if ((from < 0) != (to < 0))
                        {
                            float t = from / (from - to);
                            output[n++] = new Vertex
                            {
                                Position = Vector3.Lerp(prev.Position, next.Position, t),
                                Light = Vector2.Lerp(prev.Light, next.Light, t),
                                Plane = Vector2.Lerp(prev.Plane, next.Plane, t)
                            };
                        }
                        if (to >= 0) output[n++] = next;
                        prev = next;
                        from = to;
                    }
                    if (n < 3) return;
                    count = n;
                    (input, output) = (output, input);
                }
                int offset = Positions.Count;
                for (int i = 1; i + 1 < count; i++)
                {
                    if (Mathf.Abs(Cross(input[i].Plane - input[0].Plane, input[i + 1].Plane - input[0].Plane)) < .0001f) continue;
                    if (Positions.Count == offset)
                    {
                        Vector3 normal = Vector3.Cross(positions[b] - positions[a], positions[c] - positions[a]).normalized;
                        for (int j = 0; j < count; j++)
                        {
                            Positions.Add(input[j].Position + normal * (.0008f + Order * .0002f));
                            Luxels.Add(input[j].Light);
                            Uv.Add(Texcoord(input[j].Plane));
                        }
                    }
                    if (!Pages.TryGetValue(page, out var indices)) Pages.Add(page, indices = new List<int>());
                    indices.Add(offset); indices.Add(offset + i); indices.Add(offset + i + 1);
                }
            }
        }

        private void ReadOverlays(byte[] data, int lump, int capacity)
        {
            int stride = capacity * 4 + 96;
            using var input = new BinaryReader(new MemoryStream(data, false));
            for (int i = 0; i < data.Length / stride; i++)
            {
                int start = i * stride;
                input.BaseStream.Position = start + 4;
                int info = input.ReadInt16(), packed = input.ReadUInt16(), count = packed & 0x3fff;
                if (info < 0 || info >= bsp.Surfaces.Length || count == 0 || count > capacity) continue;
                var item = new Overlay
                {
                    Name = $"overlay {lump}:{i}", Order = packed >> 14,
                    Material = bsp.Materials[bsp.Surfaces[info].Material].Name
                };
                input.BaseStream.Position = start + 8 + capacity * 4;
                item.TextureU = new Vector2(input.ReadSingle(), input.ReadSingle());
                item.TextureV = new Vector2(input.ReadSingle(), input.ReadSingle());
                var axis = Vector3.zero;
                bool flip = false;
                for (int j = 0; j < 4; j++)
                {
                    var v = SourceBsp.Vector(input);
                    item.Quad[j] = new Vector2(v.x, v.y);
                    if (j < 3) axis[j] = v.z;
                    else flip = v.z == 1f;
                }
                item.Origin = SourceBsp.World(SourceBsp.Vector(input));
                item.U = SourceBsp.Direction(axis).normalized;
                item.V = SourceBsp.Direction(Vector3.Cross(SourceBsp.Vector(input), axis)).normalized * (flip ? -1 : 1);
                var x = item.Quad[1] - item.Quad[0];
                var y = item.Quad[2] - item.Quad[0];
                item.Sign = Mathf.Sign(x.x * y.y - x.y * y.x);
                if (lump == 45 && bsp.OverlayFades.Length >= (i + 1) * 8)
                {
                    item.Near = BitConverter.ToSingle(bsp.OverlayFades, i * 8);
                    item.Far = BitConverter.ToSingle(bsp.OverlayFades, i * 8 + 4);
                }
                for (int j = 0; j < count; j++)
                {
                    int face = BitConverter.ToInt32(data, start + 8 + j * 4);
                    if (face < 0 || face >= bsp.Faces.Length) continue;
                    if (!receivers.TryGetValue(face, out var list)) receivers.Add(face, list = new List<Overlay>());
                    list.Add(item);
                }
            }
        }

        private void BuildOverlay(GameObject parent, Overlay item, bool sky)
        {
            if (item.Positions.Count == 0) return;
            var obj = new GameObject(item.Name);
            obj.transform.SetParent(parent.transform, false);
            var mesh = Own(new Mesh { name = item.Name, indexFormat = IndexFormat.UInt32 });
            mesh.SetVertices(item.Positions);
            mesh.SetUVs(0, item.Uv);
            mesh.SetUVs(1, item.Luxels);
            mesh.subMeshCount = item.Pages.Count;
            var shared = new Material[item.Pages.Count];
            int slot = 0;
            foreach (var (page, indices) in item.Pages)
            {
                mesh.SetTriangles(indices, slot);
                var mat = Own(new Material(SurfaceMaterial(item.Material, page, unbaked: page < 0, sky: sky)));
                mat.renderQueue = (int)RenderQueue.Transparent + item.Order;
                mat.SetFloat("_ZWrite", 0);
                if (content.Material(item.Material).Blend is SourceContent.SurfaceBlend.None or SourceContent.SurfaceBlend.Blend)
                {
                    mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                    mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                }
                shared[slot++] = mat;
            }
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            obj.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = obj.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = shared;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            Ambient.ExcludeBrush(renderer);
            if (sky) IncludeInSky(renderer);
            if (item.Far > 0) obj.AddComponent<SourceOverlayFade>().Initialize(renderer, item.Origin, item.Near, item.Far);
            item.Pages.Clear();
            item.Positions.Clear();
            item.Uv.Clear();
            item.Luxels.Clear();
        }
    }

    internal sealed class SourceOverlayFade : MonoBehaviour
    {
        private Renderer target;
        private Vector3 origin;
        private float start, end;
        private MaterialPropertyBlock values;
        private static readonly int Opacity = Shader.PropertyToID("_Opacity");

        internal void Initialize(Renderer renderer, Vector3 point, float near, float far)
        {
            target = renderer;
            values = new MaterialPropertyBlock();
            origin = point;
            start = near < 0 ? far : near;
            end = far;
        }

        private void OnWillRenderObject()
        {
            var camera = Camera.current;
            if (!camera || !target) return;
            float distance = ((transform.InverseTransformPoint(camera.transform.position) - origin) / SourceBsp.Units).sqrMagnitude;
            target.GetPropertyBlock(values);
            values.SetFloat(Opacity, Mathf.Clamp01((end - distance) / Mathf.Max(.001f, end - start)));
            target.SetPropertyBlock(values);
        }
    }
}
