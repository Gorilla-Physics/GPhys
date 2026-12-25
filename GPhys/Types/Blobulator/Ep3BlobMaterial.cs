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

namespace GPhys.Types.Blobulator
{
    public static class Ep3BlobMaterial
    {
        public const string ShaderName = "GPhys/Ep3Blob";
        public const string ShaderAssetPath = "Assets/BundledAssets/GPhys/Shaders/Ep3Blob.shader";
        public const string ArmShaderName = "GPhys/Ep3BlobArm";
        public const string ArmShaderAssetPath = "Assets/BundledAssets/GPhys/Shaders/Ep3BlobArm.shader";

        public static readonly Color SkinTint = new Color(0.9f, 0.9f, 0.88f);
        public static readonly Color InteriorTint = new Color(0.95f, 0.94f, 0.92f);
        public static readonly Color BrainTint = new Color(0.95f, 0.42f, 0.36f);
        public static readonly Color BrainGlowTint = new Color(1.0f, 0.52f, 0.44f);
        public static readonly Color ArmTint = new Color(1.0f, 0.52f, 0.16f);

        static Shader s_Shader;
        static bool s_ShaderSearched;
        static Shader s_ArmShader;
        static bool s_ArmShaderSearched;
        static Texture2D s_OpacityMap;

        public static bool IsEp3BlobShader(Shader shader) =>
            shader != null && shader.isSupported && shader.FindPropertyIndex("_BlobThickness") >= 0 &&
            shader.FindPropertyIndex("_InteriorRefractStrength") >= 0 && shader.FindPropertyIndex("_ReflectionTexLeft") >= 0;

        public static bool IsEp3BlobArmShader(Shader shader) =>
            shader != null && shader.isSupported && shader.FindPropertyIndex("_ArmWidthParams") >= 0 && shader.FindPropertyIndex("_ArmColorTint") >= 0;

        public static Shader GetArmShader()
        {
            if (s_ArmShader != null || s_ArmShaderSearched) return s_ArmShader;
            s_ArmShaderSearched = true;
            s_ArmShader = PaintBlobMaterial.FindShader(ArmShaderAssetPath, ArmShaderName, IsEp3BlobArmShader);
            if (s_ArmShader == null)
            {
                Log.Warn("[Blobulator] The GPhys/Ep3BlobArm shader is missing, the Ep3 blob is drawn without its arms.");
            }
            return s_ArmShader;
        }

        public static void SetShader(Shader shader)
        {
            s_Shader = IsEp3BlobShader(shader) ? shader : null;
            s_ShaderSearched = s_Shader != null;
        }

        public static Shader GetShader()
        {
            if (s_Shader != null || s_ShaderSearched) return s_Shader;
            s_ShaderSearched = true;
            s_Shader = PaintBlobMaterial.FindShader(ShaderAssetPath, ShaderName, IsEp3BlobShader);
            if (s_Shader == null)
            {
                Log.Warn("[Blobulator] The GPhys/Ep3Blob shader is missing, the Ep3 blob falls back to URP Lit.");
            }
            return s_Shader;
        }

        public static Material CreateSkin()
        {
            Shader shader = GetShader();
            if (shader == null) return Fallback("ep3blob_skin_fallback", SkinTint, 0.8f);
            Material material = new Material(shader) { name = "blob/blob_outer" };
            material.SetTexture("_BumpMap", PaintBlobMaterial.GetNoiseNormalMap());
            material.SetTexture("_OpacityTexture", GetOpacityMap());
            material.SetTextureScale("_OpacityTexture", new Vector2(0.6f, 0.6f));
            material.EnableKeyword("_INTERIOR_LAYER");
            material.SetFloat("_InteriorEnable", 1);
            material.EnableKeyword("_OPACITY_TEXTURE");
            material.SetFloat("_UseOpacityTexture", 1);
            material.SetColor("_BaseColorTint", SkinTint);
            material.SetColor("_InteriorColor", InteriorTint);
            material.SetVector("_FresnelParams", new Vector4(0.0f, 0.5f, 2.0f, 0));
            material.SetFloat("_InteriorFogStrength", 0.035f);
            material.SetFloat("_InteriorFogLimit", 0.6f);
            material.SetFloat("_InteriorAmbientScale", 1.6f);
            material.SetFloat("_InteriorBackLightScale", 1.2f);
            material.SetFloat("_InteriorRefractStrength", 0.015f);
            material.SetFloat("_InteriorRefractBlur", 0.3f);
            material.SetFloat("_InteriorBackgroundBoost", 1.2f);
            material.SetFloat("_SpecExp", 28.0f);
            material.SetFloat("_SpecScale", 0.8f);
            material.SetFloat("_SpecExp2", 8.0f);
            material.SetFloat("_SpecScale2", 0.35f);
            material.SetFloat("_RimLightExp", 10.0f);
            material.SetFloat("_RimLightScale", 1.0f);
            material.SetFloat("_UVScale", 0.009f);
            material.SetFloat("_BumpStrength", 0.45f);
            material.SetFloat("_FresnelBumpStrength", 1.0f);
            return material;
        }

        public static Material CreateBrain()
        {
            Shader shader = GetShader();
            if (shader == null) return Fallback("ep3blob_brain_fallback", BrainTint, 0.6f);
            Material material = new Material(shader) { name = "blob/blob_inner" };
            material.SetTexture("_BumpMap", PaintBlobMaterial.GetNoiseNormalMap());
            material.DisableKeyword("_INTERIOR_LAYER");
            material.SetFloat("_InteriorEnable", 0);
            material.DisableKeyword("_OPACITY_TEXTURE");
            material.SetFloat("_UseOpacityTexture", 0);
            material.SetColor("_BaseColorTint", BrainTint);
            material.SetFloat("_DiffuseScale", 1.1f);
            material.SetFloat("_SpecExp", 20.0f);
            material.SetFloat("_SpecScale", 0.15f);
            material.SetFloat("_SpecExp2", 3.0f);
            material.SetFloat("_SpecScale2", 0.04f);
            material.SetFloat("_RimLightExp", 6.0f);
            material.SetFloat("_RimLightScale", 0.4f);
            material.SetFloat("_UVScale", 0.035f);
            material.SetFloat("_BumpStrength", 1.6f);
            material.EnableKeyword("_SELF_ILLUM_FRESNEL");
            material.SetFloat("_SelfIllumFresnelEnable", 1);
            material.SetVector("_SelfIllumFresnelParams", new Vector4(0.8f, 0.1f, 1.2f, 2.6f));
            material.SetColor("_SelfIllumTint", BrainGlowTint);
            material.SetFloat("_GlowScale", 2.6f);
            return material;
        }

        public static Material CreateArms()
        {
            Shader shader = GetArmShader();
            if (shader == null) return null;
            Material material = new Material(shader) { name = "blob/blob_inner_arms" };
            material.SetColor("_ArmColorTint", ArmTint);
            material.SetVector("_ArmWidthParams", new Vector4(1.0f, 1.1f, 0.35f, 0));
            material.SetFloat("_UVScale", 0.02f);
            material.SetFloat("_ArmEmission", 1.0f);
            material.SetVector("_SelfIllumFresnelParams", new Vector4(0.6f, 0.2f, 1.5f, 1.6f));
            material.SetColor("_SelfIllumTint", BrainGlowTint);
            return material;
        }

        static Material Fallback(string name, Color color, float smoothness)
        {
            Material material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", smoothness);
            return material;
        }

        public static Texture2D GetOpacityMap()
        {
            if (s_OpacityMap != null) return s_OpacityMap;
            const int size = 256;
            float[] noise = PaintBlobMaterial.TileableNoise(size, 4242, new[] { 4, 8, 16 }, new[] { 1.0f, 0.55f, 0.3f });
            float min = float.MaxValue, max = float.MinValue;
            foreach (float n in noise) { min = Mathf.Min(min, n); max = Mathf.Max(max, n); }
            Color32[] pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; ++i)
            {
                float t = (noise[i] - min) / Mathf.Max(max - min, 1e-5f);
                float opacity = Mathf.Lerp(0.3f, 0.7f, Mathf.SmoothStep(0.3f, 0.85f, t));
                byte v = (byte)Mathf.RoundToInt(opacity * 255);
                pixels[i] = new Color32(v, v, v, 255);
            }
            s_OpacityMap = new Texture2D(size, size, TextureFormat.RGBA32, true, true)
            {
                name = "ep3blob_opacity",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 4,
            };
            s_OpacityMap.SetPixels32(pixels);
            s_OpacityMap.Apply(true, true);
            return s_OpacityMap;
        }
    }
}
