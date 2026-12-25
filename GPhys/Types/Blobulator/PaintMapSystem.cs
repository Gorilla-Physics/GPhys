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

using UnityEngine;
using System.Collections.Generic;

namespace GPhys.Types.Blobulator
{
    public static class PaintMapSystem
    {
        public const string ShaderName = "GPhys/PaintMapDecal";
        public const string ShaderAssetPath = "Assets/BundledAssets/GPhys/Shaders/PaintMapDecal.shader";

        public static float AlphaCoat = 0.4f;

        public static Texture SplatNormalTexture;

        public static int PaintCalls { get; private set; }
        public static int PaintedReceivers { get; private set; }

        static Shader s_Shader;
        static bool s_ShaderSearched;
        static Texture2D s_FallbackSplat;
        static readonly Dictionary<Texture, Material> s_SplatMaterials = new Dictionary<Texture, Material>();

        public static bool IsPaintMapShader(Shader shader) =>
            shader != null && shader.isSupported && shader.FindPropertyIndex("_PaintMap") >= 0 &&
            shader.FindPropertyIndex("_SplatNormalMap") >= 0;

        public static Shader GetShader()
        {
            if (s_Shader != null || s_ShaderSearched) return s_Shader;
            s_ShaderSearched = true;
            s_Shader = PaintBlobMaterial.FindShader(ShaderAssetPath, ShaderName, IsPaintMapShader);
            if (s_Shader == null) Log.Warn("[Blobulator] The GPhys/PaintMapDecal shader is missing, gel is not painted on surfaces.");
            return s_Shader;
        }

        public static void SetShader(Shader shader)
        {
            s_Shader = IsPaintMapShader(shader) ? shader : null;
            s_ShaderSearched = s_Shader != null;
        }

        internal static Material CreateMaterial(Texture2D paintMap, float texelsPerMeter, float atlasSize)
        {
            Shader shader = GetShader();
            if (shader == null) return null;
            var material = new Material(shader) { name = "paintmap/surface_paint" };
            material.SetTexture("_PaintMap", paintMap);
            material.SetTexture("_SplatNormalMap", SplatNormalTexture != null ? SplatNormalTexture : GetFallbackSplat());
            material.SetFloat("_EnvMapScale", 0.12f);
            material.SetFloat("_SplatTiling", atlasSize / Mathf.Max(texelsPerMeter, 1.0f) * 1.6f);
            return material;
        }

        internal static Material GetSplatMaterial(Texture texture)
        {
            if (texture == null) return null;
            if (s_SplatMaterials.TryGetValue(texture, out Material material) && material != null) return material;
            Shader shader = PaintBlobMaterial.FindShader(ShaderAssetPath, ShaderName,
                candidate => IsPaintMapShader(candidate) && candidate.FindPropertyIndex("_ProjectedSplat") >= 0);
            if (shader == null) return null;
            material = new Material(shader) { name = "paintmap/" + texture.name };
            material.SetTexture("_PaintMap", texture);
            material.SetTexture("_SplatNormalMap", SplatNormalTexture != null ? SplatNormalTexture : GetFallbackSplat());
            material.SetFloat("_ProjectedSplat", 1f);
            material.SetFloat("_SplatTiling", 4f);
            s_SplatMaterials[texture] = material;
            return material;
        }

        public static bool Paint(Collider receiver, Vector3 position, float radiusMeters, Color32 color, bool erase = false)
        {
            MeshFilter filter = PaintMapReceiver.FindMeshFilter(receiver, false);
            if (filter == null || GetShader() == null) return false;
            PaintMapReceiver map = filter.GetComponent<PaintMapReceiver>();
            var renderer = filter.GetComponent<MeshRenderer>();
            if (map == null && (!filter.sharedMesh.isReadable || renderer.isPartOfStaticBatch)) return false;
            if (map == null)
            {
                map = filter.gameObject.AddComponent<PaintMapReceiver>();
                if (!map.Build(filter))
                {
                    Object.Destroy(map);
                    return false;
                }
                PaintedReceivers++;
            }
            PaintCalls++;
            bool painted = map.Paint(position, radiusMeters, color, AlphaCoat, erase);
            if (painted && erase) BlobulatorSystem.NotifyPaintErased(receiver, position, radiusMeters);
            return painted;
        }

        public static MeshFilter FindFilterNeedingGeometry(Collider receiver)
        {
            MeshFilter filter = PaintMapReceiver.FindMeshFilter(receiver, false);
            if (filter == null || filter.GetComponent<PaintMapReceiver>() != null || GetShader() == null) return null;
            return filter;
        }

        public static PaintMapReceiver Register(MeshFilter filter, Vector3[] vertices, int[] triangles)
        {
            if (filter == null || filter.GetComponent<PaintMapReceiver>() != null) return filter != null ? filter.GetComponent<PaintMapReceiver>() : null;
            var map = filter.gameObject.AddComponent<PaintMapReceiver>();
            if (!map.Build(filter, vertices, null, triangles))
            {
                Object.Destroy(map);
                return null;
            }
            PaintedReceivers++;
            return map;
        }

        public static bool Paint(PaintMapReceiver map, Vector3 position, float radiusMeters, Color32 color)
        {
            PaintCalls++;
            return map.Paint(position, radiusMeters, color, AlphaCoat, false);
        }

        static Texture2D GetFallbackSplat()
        {
            if (s_FallbackSplat != null) return s_FallbackSplat;
            const int size = 256;
            float[] height = PaintBlobMaterial.TileableNoise(size, 777, new[] { 4, 8, 16 }, new[] { 1.0f, 0.5f, 0.25f });
            var pixels = new Color32[size * size];
            float min = float.MaxValue, max = float.MinValue;
            foreach (float h in height) { min = Mathf.Min(min, h); max = Mathf.Max(max, h); }
            for (int y = 0; y < size; ++y)
            {
                for (int x = 0; x < size; ++x)
                {
                    float hx = height[y * size + (x + 1) % size] - height[y * size + (x + size - 1) % size];
                    float hy = height[((y + 1) % size) * size + x] - height[((y + size - 1) % size) * size + x];
                    Vector3 n = new Vector3(-hx * 6.0f, -hy * 6.0f, 1.0f).normalized;
                    float a = Mathf.Lerp(0.42f, 0.8f, (height[y * size + x] - min) / Mathf.Max(max - min, 1e-5f));
                    pixels[y * size + x] = new Color32((byte)((n.x * 0.5f + 0.5f) * 255), (byte)((n.y * 0.5f + 0.5f) * 255), (byte)((n.z * 0.5f + 0.5f) * 255), (byte)(a * 255));
                }
            }
            s_FallbackSplat = new Texture2D(size, size, TextureFormat.RGBA32, true, true) { name = "paintmap_splat_fallback", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear };
            s_FallbackSplat.SetPixels32(pixels);
            s_FallbackSplat.Apply(true, true);
            return s_FallbackSplat;
        }
    }
}
