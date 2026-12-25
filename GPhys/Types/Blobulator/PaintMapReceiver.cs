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
using UnityEngine;
using UnityEngine.Rendering;

namespace GPhys.Types.Blobulator
{
    public class PaintMapReceiver : MonoBehaviour
    {
        const float SHELL_OFFSET = 0.002f;
        const float PAINT_BIAS = 0.1f;
        const float PAINT_NOISE = 0.1f;
        const float MAX_BORDER_ALPHA = 0.7f;
        const int CHART_PADDING = 2;

        struct Chart
        {
            public int Axis;
            public Vector2 Min;
            public Vector2Int Offset;
            public Vector2Int Size;
        }

        public float TexelsPerMeter = 24.0f;
        public int MaxAtlasSize = 1024;

        MeshFilter m_Filter;
        Vector3 m_Scale = Vector3.one;
        Vector3[] m_Positions;
        int[] m_Triangles;
        Vector3[] m_FaceNormals;
        Vector3[] m_TriMin, m_TriMax;
        int[] m_TriChart;
        Chart[] m_Charts;
        int m_AtlasWidth, m_AtlasHeight;
        Color32[] m_Pixels;
        Texture2D m_Texture;
        bool m_Dirty;
        GameObject m_Shell;
        Mesh m_ShellMesh;
        Material m_Material;
        int m_PaintCount;
        readonly Dictionary<int, (float Alpha, float MaxAlpha)> m_SplatTexels = new Dictionary<int, (float, float)>();

        public bool IsBuilt => m_Pixels != null;
        public int PaintCount => m_PaintCount;
        public GameObject Shell => m_Shell;
        public Texture2D PaintMap => m_Texture;
        public int ChartCount => m_Charts != null ? m_Charts.Length : 0;
        public Vector2Int AtlasSize => new Vector2Int(m_AtlasWidth, m_AtlasHeight);

        public static MeshFilter FindMeshFilter(Collider collider, bool requireReadable = true)
        {
            if (collider == null || collider is TerrainCollider) return null;
            MeshFilter filter = collider.GetComponent<MeshFilter>();
            if (Usable(filter)) return filter;
            foreach (var child in collider.GetComponentsInChildren<MeshFilter>())
                if (Usable(child)) return child;
            filter = collider.GetComponentInParent<MeshFilter>();
            return Usable(filter) ? filter : null;

            bool Usable(MeshFilter candidate) => candidate != null && candidate.sharedMesh != null &&
                (!requireReadable || candidate.sharedMesh.isReadable) && candidate.GetComponent<MeshRenderer>() != null &&
                candidate.GetComponentInParent<PaintMapReceiver>()?.Shell != candidate.gameObject;
        }

        public bool Build(MeshFilter filter)
        {
            Mesh source = filter.sharedMesh;
            if (source == null || !source.isReadable) return false;
            var triangleList = new List<int>();
            for (int s = 0; s < source.subMeshCount; ++s)
            {
                if (source.GetTopology(s) != MeshTopology.Triangles) continue;
                triangleList.AddRange(source.GetTriangles(s));
            }
            return Build(filter, source.vertices, source.normals, triangleList.ToArray());
        }

        public bool Build(MeshFilter filter, Vector3[] vertices, Vector3[] vertexNormals, int[] triangles)
        {
            m_Filter = filter;
            if (vertices == null || triangles == null || filter == null) return false;
            Vector3 lossy = filter.transform.lossyScale;
            m_Scale = new Vector3(Mathf.Abs(lossy.x), Mathf.Abs(lossy.y), Mathf.Abs(lossy.z));
            m_Triangles = triangles;
            int triangleCount = m_Triangles.Length / 3;
            if (triangleCount == 0) return false;

            m_Positions = new Vector3[vertices.Length];
            for (int v = 0; v < vertices.Length; ++v) m_Positions[v] = Vector3.Scale(vertices[v], m_Scale);

            m_FaceNormals = new Vector3[triangleCount];
            m_TriMin = new Vector3[triangleCount];
            m_TriMax = new Vector3[triangleCount];
            var bucket = new int[triangleCount];
            for (int t = 0; t < triangleCount; ++t)
            {
                Vector3 a = m_Positions[m_Triangles[t * 3]], b = m_Positions[m_Triangles[t * 3 + 1]], c = m_Positions[m_Triangles[t * 3 + 2]];
                Vector3 n = Vector3.Cross(b - a, c - a);
                m_FaceNormals[t] = n.sqrMagnitude > 1e-14f ? n.normalized : Vector3.up;
                m_TriMin[t] = Vector3.Min(a, Vector3.Min(b, c));
                m_TriMax[t] = Vector3.Max(a, Vector3.Max(b, c));
                Vector3 an = new Vector3(Mathf.Abs(m_FaceNormals[t].x), Mathf.Abs(m_FaceNormals[t].y), Mathf.Abs(m_FaceNormals[t].z));
                int axis = an.x >= an.y && an.x >= an.z ? 0 : (an.y >= an.z ? 1 : 2);
                float sign = axis == 0 ? m_FaceNormals[t].x : axis == 1 ? m_FaceNormals[t].y : m_FaceNormals[t].z;
                bucket[t] = axis * 2 + (sign < 0 ? 1 : 0);
            }

            var weld = new Dictionary<(int, int, int), int>();
            int[] vertexGroup = new int[vertices.Length];
            for (int v = 0; v < vertices.Length; ++v)
            {
                var key = (Mathf.RoundToInt(m_Positions[v].x * 2000), Mathf.RoundToInt(m_Positions[v].y * 2000), Mathf.RoundToInt(m_Positions[v].z * 2000));
                if (!weld.TryGetValue(key, out int group)) { group = weld.Count; weld[key] = group; }
                vertexGroup[v] = group;
            }
            var parent = new int[triangleCount];
            for (int t = 0; t < triangleCount; ++t) parent[t] = t;
            int Find(int x) { while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; } return x; }
            var owner = new Dictionary<(int, int), int>();
            for (int t = 0; t < triangleCount; ++t)
            {
                for (int k = 0; k < 3; ++k)
                {
                    var key = (vertexGroup[m_Triangles[t * 3 + k]], bucket[t]);
                    if (owner.TryGetValue(key, out int other)) parent[Find(t)] = Find(other);
                    else owner[key] = t;
                }
            }
            var chartOfRoot = new Dictionary<int, int>();
            m_TriChart = new int[triangleCount];
            var chartAxes = new List<int>();
            for (int t = 0; t < triangleCount; ++t)
            {
                int root = Find(t);
                if (!chartOfRoot.TryGetValue(root, out int chart)) { chart = chartOfRoot.Count; chartOfRoot[root] = chart; chartAxes.Add(bucket[t] / 2); }
                m_TriChart[t] = chart;
            }
            m_Charts = new Chart[chartAxes.Count];
            for (int c = 0; c < m_Charts.Length; ++c) m_Charts[c].Axis = chartAxes[c];

            var min = new Vector2[m_Charts.Length];
            var max = new Vector2[m_Charts.Length];
            for (int c = 0; c < m_Charts.Length; ++c) { min[c] = new Vector2(float.MaxValue, float.MaxValue); max[c] = new Vector2(float.MinValue, float.MinValue); }
            for (int t = 0; t < triangleCount; ++t)
            {
                int c = m_TriChart[t];
                for (int k = 0; k < 3; ++k)
                {
                    Vector2 uv = ChartSpace(m_Charts[c].Axis, m_Positions[m_Triangles[t * 3 + k]]);
                    min[c] = Vector2.Min(min[c], uv);
                    max[c] = Vector2.Max(max[c], uv);
                }
            }

            float density = TexelsPerMeter;
            int atlas = 0;
            Vector2Int[] offsets = null;
            for (int attempt = 0; attempt < 24; ++attempt)
            {
                var sizes = new Vector2Int[m_Charts.Length];
                for (int c = 0; c < m_Charts.Length; ++c)
                    sizes[c] = new Vector2Int(Mathf.CeilToInt((max[c].x - min[c].x) * density) + 2 * CHART_PADDING,
                                              Mathf.CeilToInt((max[c].y - min[c].y) * density) + 2 * CHART_PADDING);
                atlas = Pack(sizes, MaxAtlasSize, out offsets);
                if (atlas > 0)
                {
                    for (int c = 0; c < m_Charts.Length; ++c) { m_Charts[c].Size = sizes[c]; m_Charts[c].Offset = offsets[c]; m_Charts[c].Min = min[c]; }
                    break;
                }
                density *= 0.8f;
            }
            if (atlas <= 0) return false;
            m_AtlasWidth = m_AtlasHeight = atlas;
            m_Pixels = new Color32[atlas * atlas];
            m_Texture = new Texture2D(atlas, atlas, TextureFormat.RGBA32, false, true)
            {
                name = "paintmap",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            m_Texture.SetPixels32(m_Pixels);
            m_Texture.Apply(false);
            m_Density = density;

            BuildShell(vertices, vertexNormals);
            return true;
        }

        float m_Density;

        static Vector2 ChartSpace(int axis, Vector3 p)
        {
            switch (axis)
            {
                case 0: return new Vector2(p.z, p.y);
                case 1: return new Vector2(p.x, p.z);
                default: return new Vector2(p.x, p.y);
            }
        }

        static Vector3 ChartTangent(int axis)
        {
            switch (axis)
            {
                case 0: return Vector3.forward;
                default: return Vector3.right;
            }
        }

        static Vector3 ChartBitangent(int axis)
        {
            switch (axis)
            {
                case 1: return Vector3.forward;
                default: return Vector3.up;
            }
        }

        Vector2 ToTexel(int chart, Vector3 p)
        {
            Vector2 cs = ChartSpace(m_Charts[chart].Axis, p) - m_Charts[chart].Min;
            return new Vector2(m_Charts[chart].Offset.x + CHART_PADDING + cs.x * m_Density, m_Charts[chart].Offset.y + CHART_PADDING + cs.y * m_Density);
        }

        static int Pack(Vector2Int[] sizes, int max, out Vector2Int[] offsets)
        {
            offsets = new Vector2Int[sizes.Length];
            var order = new int[sizes.Length];
            for (int i = 0; i < order.Length; ++i) order[i] = i;
            Array.Sort(order, (a, b) => sizes[b].y.CompareTo(sizes[a].y));
            for (int atlas = 64; atlas <= max; atlas *= 2)
            {
                int x = 0, y = 0, shelf = 0;
                bool fits = true;
                foreach (int i in order)
                {
                    Vector2Int size = sizes[i];
                    if (size.x > atlas || size.y > atlas) { fits = false; break; }
                    if (x + size.x > atlas) { x = 0; y += shelf; shelf = 0; }
                    if (y + size.y > atlas) { fits = false; break; }
                    offsets[i] = new Vector2Int(x, y);
                    x += size.x;
                    shelf = Mathf.Max(shelf, size.y);
                }
                if (fits) return atlas;
            }
            return 0;
        }

        void BuildShell(Vector3[] vertices, Vector3[] vertexNormals)
        {
            int triangleCount = m_Triangles.Length / 3;
            var positions = new Vector3[triangleCount * 3];
            var normals = new Vector3[triangleCount * 3];
            var tangents = new Vector4[triangleCount * 3];
            var uvs = new Vector2[triangleCount * 3];
            var indices = new int[triangleCount * 3];
            float atlas = m_AtlasWidth;
            for (int t = 0; t < triangleCount; ++t)
            {
                int chart = m_TriChart[t];
                Vector3 tangent = ChartTangent(m_Charts[chart].Axis);
                for (int k = 0; k < 3; ++k)
                {
                    int v = m_Triangles[t * 3 + k];
                    int o = t * 3 + k;
                    Vector3 normal = vertexNormals != null && vertexNormals.Length == vertices.Length ? vertexNormals[v] : Vector3.zero;
                    if (normal.sqrMagnitude < 1e-6f) normal = Vector3.Scale(m_FaceNormals[t], m_Scale);
                    normal.Normalize();
                    Vector3 worldNormal = m_Filter.transform.worldToLocalMatrix.transpose.MultiplyVector(normal).normalized;
                    positions[o] = vertices[v] + m_Filter.transform.InverseTransformVector(worldNormal * SHELL_OFFSET);
                    normals[o] = normal;
                    Vector3 projected = tangent - normal * Vector3.Dot(tangent, normal);
                    if (projected.sqrMagnitude < 1e-6f) projected = Vector3.Cross(normal, Vector3.up);
                    projected.Normalize();
                    float handedness = Vector3.Dot(Vector3.Cross(normal, projected), ChartBitangent(m_Charts[chart].Axis)) >= 0 ? 1.0f : -1.0f;
                    tangents[o] = new Vector4(projected.x, projected.y, projected.z, handedness);
                    Vector2 texel = ToTexel(chart, m_Positions[v]);
                    uvs[o] = new Vector2(texel.x / atlas, texel.y / atlas);
                    indices[o] = o;
                }
            }
            m_ShellMesh = new Mesh { name = "paintmap shell", indexFormat = positions.Length > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m_ShellMesh.vertices = positions;
            m_ShellMesh.normals = normals;
            m_ShellMesh.tangents = tangents;
            m_ShellMesh.uv = uvs;
            m_ShellMesh.triangles = indices;
            m_ShellMesh.RecalculateBounds();

            m_Shell = new GameObject("PaintMapShell");
            m_Shell.transform.SetParent(m_Filter.transform, false);
            m_Shell.AddComponent<MeshFilter>().sharedMesh = m_ShellMesh;
            var renderer = m_Shell.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = true;
            m_Material = PaintMapSystem.CreateMaterial(m_Texture, m_Density, atlas);
            renderer.sharedMaterial = m_Material;
        }

        public bool Paint(Vector3 worldPosition, float radiusMeters, Color32 color, float coat, bool erase = false)
        {
            if (!IsBuilt || m_Filter == null || !float.IsFinite(radiusMeters) || radiusMeters <= 0f) return false;
            Transform t = m_Filter.transform;
            Vector3 center = Vector3.Scale(t.InverseTransformPoint(worldPosition), m_Scale);
            float radius = radiusMeters;
            bool changed = false;
            m_SplatTexels.Clear();
            int triangleCount = m_Triangles.Length / 3;
            for (int tri = 0; tri < triangleCount; ++tri)
            {
                if (m_TriMax[tri].x < center.x - radius || m_TriMin[tri].x > center.x + radius ||
                    m_TriMax[tri].y < center.y - radius || m_TriMin[tri].y > center.y + radius ||
                    m_TriMax[tri].z < center.z - radius || m_TriMin[tri].z > center.z + radius) continue;
                PaintTriangle(tri, center, radius);
            }
            foreach (var texel in m_SplatTexels)
                changed |= BlendTexel(texel.Key % m_AtlasWidth, texel.Key / m_AtlasWidth, color,
                    texel.Value.Alpha, coat, texel.Value.MaxAlpha, erase);
            bool touched = m_SplatTexels.Count > 0;
            if (changed) m_Dirty = true;
            if (touched) m_PaintCount++;
            return touched;
        }

        void PaintTriangle(int tri, Vector3 center, float radius)
        {
            Vector3 a = m_Positions[m_Triangles[tri * 3]], b = m_Positions[m_Triangles[tri * 3 + 1]], c = m_Positions[m_Triangles[tri * 3 + 2]];
            Vector3 normal = m_FaceNormals[tri];
            float distFromPlane = Vector3.Dot(center - a, normal);
            float absDist = Mathf.Abs(distFromPlane);
            if (absDist >= radius) return;
            float circleRadius = Mathf.Sqrt(radius * radius - absDist * absDist);
            float centerAlpha = absDist / radius;
            Vector3 projectedCenter = center - normal * distFromPlane;

            int chart = m_TriChart[tri];
            Vector2 ta = ToTexel(chart, a), tb = ToTexel(chart, b), tc = ToTexel(chart, c);
            Vector2 centerTexel = ToTexel(chart, projectedCenter);
            float texelRadius = circleRadius * m_Density;
            int x0 = Mathf.Max(Mathf.FloorToInt(Mathf.Min(ta.x, Mathf.Min(tb.x, tc.x)) - 1.5f), Mathf.FloorToInt(centerTexel.x - texelRadius - 1));
            int x1 = Mathf.Min(Mathf.CeilToInt(Mathf.Max(ta.x, Mathf.Max(tb.x, tc.x)) + 1.5f), Mathf.CeilToInt(centerTexel.x + texelRadius + 1));
            int y0 = Mathf.Max(Mathf.FloorToInt(Mathf.Min(ta.y, Mathf.Min(tb.y, tc.y)) - 1.5f), Mathf.FloorToInt(centerTexel.y - texelRadius - 1));
            int y1 = Mathf.Min(Mathf.CeilToInt(Mathf.Max(ta.y, Mathf.Max(tb.y, tc.y)) + 1.5f), Mathf.CeilToInt(centerTexel.y + texelRadius + 1));
            Chart ch = m_Charts[chart];
            x0 = Mathf.Max(x0, ch.Offset.x); y0 = Mathf.Max(y0, ch.Offset.y);
            x1 = Mathf.Min(x1, ch.Offset.x + ch.Size.x); y1 = Mathf.Min(y1, ch.Offset.y + ch.Size.y);
            if (x1 <= x0 || y1 <= y0) return;

            Vector2 e0 = tb - ta, e1 = tc - ta;
            float det = e0.x * e1.y - e0.y * e1.x;
            if (Mathf.Abs(det) < 1e-8f) return;
            float invDet = 1.0f / det;
            for (int y = y0; y < y1; ++y)
            {
                for (int x = x0; x < x1; ++x)
                {
                    Vector2 p = new Vector2(x + 0.5f, y + 0.5f) - ta;
                    float v = (p.x * e1.y - p.y * e1.x) * invDet;
                    float w = (e0.x * p.y - e0.y * p.x) * invDet;
                    float u = 1.0f - v - w;
                    bool inside = u >= 0 && v >= 0 && w >= 0;
                    const float tolerance = 0.75f;
                    float lowest = Mathf.Min(u, Mathf.Min(v, w));
                    if (!inside)
                    {
                        float edge = Mathf.Max(e0.magnitude, e1.magnitude, (tc - tb).magnitude);
                        if (-lowest * edge > tolerance) continue;
                    }
                    float cu = Mathf.Clamp01(u), cv = Mathf.Clamp01(v), cw = Mathf.Clamp01(w);
                    float sum = cu + cv + cw;
                    if (sum < 1e-6f) continue;
                    cu /= sum; cv /= sum; cw /= sum;
                    Vector3 q = a * cu + b * cv + c * cw;
                    float ratio = Mathf.Clamp01(centerAlpha + (q - projectedCenter).magnitude / circleRadius);
                    if (ratio >= 1f) continue;
                    float alpha = 1.0f - Bias(ratio, PAINT_BIAS);
                    int index = y * m_AtlasWidth + x;
                    uint noise = unchecked((uint)(index + m_PaintCount * 73856093));
                    noise = unchecked((noise ^ (noise >> 16)) * 2246822519u);
                    alpha = Mathf.Clamp01(alpha + ((noise & 65535) / 32767.5f - 1f) * PAINT_NOISE);
                    if (alpha <= 0.0f) continue;
                    float maxAlpha = inside ? 1.0f : MAX_BORDER_ALPHA;
                    if (m_SplatTexels.TryGetValue(index, out var previous))
                    {
                        alpha = Mathf.Max(alpha, previous.Alpha);
                        maxAlpha = Mathf.Max(maxAlpha, previous.MaxAlpha);
                    }
                    m_SplatTexels[index] = (alpha, maxAlpha);
                }
            }
        }

        bool BlendTexel(int x, int y, Color32 color, float alpha, float coat, float maxAlpha, bool erase)
        {
            int index = y * m_AtlasWidth + x;
            Color32 old = m_Pixels[index];
            float oldAlpha = old.a / 255.0f;
            float newAlpha = erase ? 0.0f : Mathf.Clamp(oldAlpha + coat * alpha, 0.0f, Mathf.Max(maxAlpha, oldAlpha));
            if (!erase && newAlpha < oldAlpha) newAlpha = oldAlpha;
            byte a = (byte)Mathf.RoundToInt(newAlpha * 255.0f);
            Color32 result = erase || a == 0
                ? new Color32(0, 0, 0, 0)
                : new Color32((byte)(color.r * newAlpha), (byte)(color.g * newAlpha), (byte)(color.b * newAlpha), a);
            if (result.r == old.r && result.g == old.g && result.b == old.b && result.a == old.a) return false;
            m_Pixels[index] = result;
            return true;
        }

        static float Bias(float x, float bias)
        {
            return Mathf.Pow(x, Mathf.Log(bias) / Mathf.Log(0.5f));
        }

        public Vector2 PaintedSizeMeters()
        {
            if (m_Pixels == null || m_Density <= 0f) return Vector2.zero;
            int minX = m_AtlasWidth, minY = m_AtlasHeight, maxX = -1, maxY = -1;
            for (int y = 0; y < m_AtlasHeight; ++y)
            {
                for (int x = 0; x < m_AtlasWidth; ++x)
                {
                    if (m_Pixels[y * m_AtlasWidth + x].a == 0) continue;
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
            }
            return maxX < 0 ? Vector2.zero : new Vector2((maxX - minX + 1) / m_Density, (maxY - minY + 1) / m_Density);
        }

        public int CoveredTexels()
        {
            int count = 0;
            if (m_Pixels == null) return 0;
            foreach (Color32 p in m_Pixels) if (p.a > 127) count++;
            return count;
        }

        public void Clear()
        {
            if (m_Pixels == null) return;
            Array.Clear(m_Pixels, 0, m_Pixels.Length);
            m_Dirty = true;
        }

        void LateUpdate()
        {
            if (!m_Dirty || m_Texture == null) return;
            m_Dirty = false;
            m_Texture.SetPixels32(m_Pixels);
            m_Texture.Apply(false);
        }

        void OnDestroy()
        {
            if (m_Shell != null) Destroy(m_Shell);
            if (m_ShellMesh != null) Destroy(m_ShellMesh);
            if (m_Texture != null) Destroy(m_Texture);
            if (m_Material != null) Destroy(m_Material);
        }
    }
}
