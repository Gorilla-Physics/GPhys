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

using System.IO;
using UnityEngine;

namespace GPhys.Types.Blobulator
{
    public enum PaintPowerType
    {
        Bounce,
        Speed,
        Portal,
        Erase,
    }

    public static class PaintBlobMaterial
    {
        public const string ShaderName = "GPhys/PaintBlob";
        public const string ShaderAssetPath = "Assets/BundledAssets/GPhys/Shaders/PaintBlob.shader";
        public const string EmbeddedBundleName = "GPhys.PaintBlobShader";

        static Shader s_Shader;
        static bool s_ShaderSearched;
        static Texture2D s_NoiseNormalMap;

        public static Color GetPaintColor(PaintPowerType type)
        {
            switch (type)
            {
                case PaintPowerType.Speed: return new Color32(255, 106, 0, 255);
                case PaintPowerType.Bounce: return new Color32(0, 165, 255, 255);
                case PaintPowerType.Portal: return new Color32(128, 128, 128, 255);
                default: return new Color32(255, 255, 255, 255);
            }
        }

        public static bool IsPaintBlobShader(Shader shader) =>
            shader != null && shader.isSupported && shader.FindPropertyIndex("_InteriorRefractStrength") >= 0 &&
            shader.FindPropertyIndex("_ReflectionTexLeft") >= 0;

        public static void SetShader(Shader shader)
        {
            s_Shader = IsPaintBlobShader(shader) ? shader : null;
            s_ShaderSearched = s_Shader != null;
        }

        public static Shader GetShader()
        {
            if (s_Shader != null || s_ShaderSearched)
            {
                return s_Shader;
            }
            s_ShaderSearched = true;
            s_Shader = FindShader(ShaderAssetPath, ShaderName, IsPaintBlobShader);
            if (s_Shader == null)
            {
                Log.Warn("[Blobulator] The GPhys/PaintBlob shader is missing, paint blobs fall back to URP Lit.");
            }
            return s_Shader;
        }

        static System.Collections.Generic.Dictionary<string, Shader> s_EmbeddedShaders;

        internal static Shader FindShader(string assetPath, string shaderName, System.Func<Shader, bool> isValid)
        {
            AssetBundle mainBundle = null;
            try { mainBundle = Plugin.Instance != null ? Plugin.Instance.AssetBundle : null; }
            catch { mainBundle = null; }
            Shader loaded = mainBundle != null ? mainBundle.LoadAsset<Shader>(assetPath) : null;
            if (isValid(loaded)) return loaded;

            loaded = Shader.Find(shaderName);
            if (isValid(loaded)) return loaded;

            if (s_EmbeddedShaders == null)
            {
                s_EmbeddedShaders = new System.Collections.Generic.Dictionary<string, Shader>(System.StringComparer.OrdinalIgnoreCase);
                using (Stream resource = typeof(PaintBlobMaterial).Assembly.GetManifestResourceStream(EmbeddedBundleName))
                {
                    if (resource != null)
                    {
                        using (MemoryStream data = new MemoryStream())
                        {
                            resource.CopyTo(data);
                            AssetBundle bundle = AssetBundle.LoadFromMemory(data.ToArray());
                            if (bundle != null)
                            {
                                foreach (string name in bundle.GetAllAssetNames())
                                {
                                    Shader shader = bundle.LoadAsset<Shader>(name);
                                    if (shader != null) s_EmbeddedShaders[name] = shader;
                                }
                                bundle.Unload(false);
                            }
                        }
                    }
                }
            }
            return s_EmbeddedShaders.TryGetValue(assetPath, out loaded) && isValid(loaded) ? loaded : null;
        }

        public static bool SimpleLook = true;

        public static Material Create(PaintPowerType type)
        {
            Color color = GetPaintColor(type);
            Shader shader = GetShader();
            Material material;
            if (shader != null)
            {
                material = new Material(shader) { name = "paintblobs/blob_surface_" + type.ToString().ToLowerInvariant() };
                material.SetColor("_BaseColorTint", color);
                material.SetTexture("_BumpMap", GetNoiseNormalMap());
                if (SimpleLook)
                {
                    material.DisableKeyword("_INTERIOR_LAYER");
                    material.SetFloat("_InteriorEnable", 0.0f);
                    material.SetFloat("_BumpStrength", 0.3f);
                    material.SetFloat("_FakeSmoothness", 1.0f);
                    material.SetFloat("_EnvMapScale", 0.3f);
                    material.SetFloat("_SpecExp", 80.0f);
                    material.SetFloat("_SpecScale", 0.9f);
                    material.SetFloat("_SpecExp2", 12.0f);
                    material.SetFloat("_SpecScale2", 0.3f);
                    material.SetFloat("_DiffuseScale", 0.7f);
                }
                else
                {
                    material.EnableKeyword("_INTERIOR_LAYER");
                    material.SetFloat("_InteriorEnable", 1.0f);
                }
            }
            else
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "paintblob_fallback" };
                material.SetColor("_BaseColor", color);
                material.SetFloat("_Smoothness", 0.9f);
            }
            return material;
        }

        public static Texture2D GetNoiseNormalMap()
        {
            if (s_NoiseNormalMap != null)
            {
                return s_NoiseNormalMap;
            }
            const int size = 512;
            const float averageTilt = 0.22f;
            float[] height = TileableNoise(size, 1337, new[] { 5, 10, 20, 40 }, new[] { 1.0f, 0.5f, 0.25f, 0.125f });
            float[] slopeX = new float[size * size];
            float[] slopeY = new float[size * size];
            double tiltSum = 0;
            for (int y = 0; y < size; ++y)
            {
                for (int x = 0; x < size; ++x)
                {
                    int i = y * size + x;
                    slopeX[i] = height[y * size + (x + 1) % size] - height[y * size + (x + size - 1) % size];
                    slopeY[i] = height[((y + 1) % size) * size + x] - height[((y + size - 1) % size) * size + x];
                    tiltSum += System.Math.Sqrt(slopeX[i] * slopeX[i] + slopeY[i] * slopeY[i]);
                }
            }
            float strength = tiltSum > 0 ? (float)(averageTilt / (tiltSum / (size * size))) : 1.0f;
            Color32[] pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; ++i)
            {
                Vector3 n = new Vector3(-slopeX[i] * strength, -slopeY[i] * strength, 1.0f).normalized;
                pixels[i] = new Color32((byte)Mathf.RoundToInt((n.x * 0.5f + 0.5f) * 255), (byte)Mathf.RoundToInt((n.y * 0.5f + 0.5f) * 255), (byte)Mathf.RoundToInt((n.z * 0.5f + 0.5f) * 255), 255);
            }
            s_NoiseNormalMap = new Texture2D(size, size, TextureFormat.RGBA32, true, true)
            {
                name = "paintblob_noise_normal",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8,
            };
            s_NoiseNormalMap.SetPixels32(pixels);
            s_NoiseNormalMap.Apply(true, true);
            return s_NoiseNormalMap;
        }

        internal static float[] TileableNoise(int size, int seed, int[] periods, float[] amplitudes)
        {
            float[] height = new float[size * size];
            System.Random random = new System.Random(seed);
            for (int o = 0; o < periods.Length; ++o)
            {
                int period = periods[o];
                float[] gx = new float[period * period];
                float[] gy = new float[period * period];
                for (int i = 0; i < gx.Length; ++i)
                {
                    double angle = random.NextDouble() * System.Math.PI * 2.0;
                    gx[i] = (float)System.Math.Cos(angle);
                    gy[i] = (float)System.Math.Sin(angle);
                }
                for (int y = 0; y < size; ++y)
                {
                    float fy = (float)y * period / size;
                    int y0 = (int)fy;
                    float ty = fy - y0;
                    int y1 = (y0 + 1) % period;
                    float sy = ty * ty * ty * (ty * (ty * 6 - 15) + 10);
                    for (int x = 0; x < size; ++x)
                    {
                        float fx = (float)x * period / size;
                        int x0 = (int)fx;
                        float tx = fx - x0;
                        int x1 = (x0 + 1) % period;
                        float sx = tx * tx * tx * (tx * (tx * 6 - 15) + 10);
                        int i00 = y0 * period + x0, i10 = y0 * period + x1, i01 = y1 * period + x0, i11 = y1 * period + x1;
                        float n00 = gx[i00] * tx + gy[i00] * ty;
                        float n10 = gx[i10] * (tx - 1) + gy[i10] * ty;
                        float n01 = gx[i01] * tx + gy[i01] * (ty - 1);
                        float n11 = gx[i11] * (tx - 1) + gy[i11] * (ty - 1);
                        float a = n00 + (n10 - n00) * sx;
                        float c = n01 + (n11 - n01) * sx;
                        height[y * size + x] += (a + (c - a) * sy) * amplitudes[o];
                    }
                }
            }
            return height;
        }
    }
}
