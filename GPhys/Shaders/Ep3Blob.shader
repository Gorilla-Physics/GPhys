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
//
// URP port of the Episode 3 blob shader (materialsystem/stdshaders/blob_vs30.fxc, blob_ps30.fxc, blob_helper.h),
// used by the npc_blob skin (blob_outer_material) and its brain (blob_inner_material, outer layer only).
// The math runs in Source units (1 unit = 0.019 m) so every constant matches the original.
// Source reads the frame buffer through g_tScreen after drawing the brain; here the background (brain included,
// it sits on a captured layer) comes from VisualDisplacement's per-eye _ReflectionTexLeft / _ReflectionTexRight.
// Source measured the eye ray's distance through the blob from a back face pass written into destination alpha
// (BACK_SURFACE); that pass is off in the shipped code paths we can reproduce, so the thickness is estimated from
// the blob's size (_BlobThickness, set every frame by Ep3BlobSimulation) and the view angle instead.
Shader "GPhys/Ep3Blob"
{
    Properties
    {
        [MainTexture] _BaseTexture ("Base Texture ($basetexture, alpha = tint mask)", 2D) = "white" {}
        [Normal] _BumpMap ("Normal Map ($bumpmap)", 2D) = "bump" {}
        _SpecMask ("Spec Mask ($specmask)", 2D) = "white" {}
        _OpacityTexture ("Opacity Texture ($opacitytexture)", 2D) = "black" {}
        [Toggle(_OPACITY_TEXTURE)] _UseOpacityTexture ("Use Opacity Texture", Float) = 1

        _ReflectionTexLeft ("Screen Left", 2D) = "black" {}
        _ReflectionTexRight ("Screen Right", 2D) = "black" {}

        _BaseColorTint ("Base Color Tint ($basecolortint)", Color) = (1, 1, 1, 1)
        _FresnelParams ("Translucent Fresnel ($translucentfresnelminmaxexp)", Vector) = (0, 0.5, 2, 0)
        [Toggle(_INTERIOR_LAYER)] _InteriorEnable ("Interior Layer ($interior)", Float) = 1
        _InteriorFogStrength ("Interior Fog Strength ($interior_fogstrength)", Float) = 0.06
        _InteriorFogLimit ("Interior Fog Limit ($interior_foglimit)", Float) = 0.8
        _InteriorBackgroundBoost ("Interior Background Boost ($interior_backgroundboost)", Float) = 0
        _InteriorAmbientScale ("Interior Ambient Scale ($interior_ambientscale)", Float) = 0.3
        _InteriorBackLightScale ("Interior Back Light Scale ($interior_backlightscale)", Float) = 0.3
        _InteriorColor ("Interior Color ($interior_color)", Color) = (0.5, 0.5, 0.5, 1)
        _InteriorRefractStrength ("Interior Refract Strength ($interior_refractstrength)", Float) = 0.015
        _InteriorRefractBlur ("Interior Refract Blur ($interior_refractblur)", Float) = 0.2
        _BlobThickness ("Blob Thickness, Source units", Float) = 48
        _DiffuseScale ("Diffuse Scale ($diffusescale)", Float) = 1
        _SpecExp ("Phong Exponent ($phongexponent)", Float) = 1
        _SpecScale ("Phong Boost ($phongboost)", Float) = 1
        _SpecExp2 ("Phong Exponent 2 ($phongexponent2)", Float) = 1
        _SpecScale2 ("Phong Boost 2 ($phongboost2)", Float) = 1
        _RimLightExp ("Rim Light Exponent ($rimlightexponent)", Float) = 10
        _RimLightScale ("Rim Light Boost ($rimlightboost)", Float) = 1
        _UVScale ("UV Scale per Source unit ($uvscale)", Float) = 0.02
        _UVProjOffset ("UV Projection Offset, meters ($uvprojoffset)", Vector) = (0, 0, 0, 0)
        _BumpStrength ("Bump Strength ($bumpstrength)", Float) = 1
        _FresnelBumpStrength ("Fresnel Bump Strength ($fresnelbumpstrength)", Float) = 1
        _BlobOpacity ("Blob Opacity (vertex alpha)", Range(0, 1)) = 1
        [Toggle(_SELF_ILLUM_FRESNEL)] _SelfIllumFresnelEnable ("Self Illum Fresnel ($selfillumfresnel)", Float) = 0
        _SelfIllumFresnelParams ("Self Illum Fresnel scale, bias, exp, brightness ($selfillumfresnelminmaxexp)", Vector) = (0, 1, 1, 1)
        _SelfIllumTint ("Self Illum Tint ($selfillumtint)", Color) = (1, 1, 1, 1)
        _GlowScale ("Glow Scale ($glowscale)", Float) = 1
        _PulseColor ("Pulse Color (arm pulses reaching the core, set per frame)", Color) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry+10"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        #define BLOB_UNITS_PER_METER 39.37007874

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseTexture_ST;
            float4 _BumpMap_ST;
            float4 _SpecMask_ST;
            float4 _OpacityTexture_ST;
            float4 _BaseColorTint;
            float4 _FresnelParams;
            float4 _UVProjOffset;
            float4 _InteriorColor;
            float _InteriorFogStrength;
            float _InteriorFogLimit;
            float _InteriorBackgroundBoost;
            float _InteriorAmbientScale;
            float _InteriorBackLightScale;
            float _InteriorRefractStrength;
            float _InteriorRefractBlur;
            float _BlobThickness;
            float _DiffuseScale;
            float _SpecExp;
            float _SpecScale;
            float _SpecExp2;
            float _SpecScale2;
            float _RimLightExp;
            float _RimLightScale;
            float _UVScale;
            float _BumpStrength;
            float _FresnelBumpStrength;
            float _BlobOpacity;
            float4 _SelfIllumFresnelParams;
            float4 _SelfIllumTint;
            float4 _PulseColor;
            float _GlowScale;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode" = "UniversalForward" }

            Cull Back
            ZWrite On
            ZTest LEqual
            Blend Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag

            #pragma shader_feature_local _INTERIOR_LAYER
            #pragma shader_feature_local _OPACITY_TEXTURE
            #pragma shader_feature_local _SELF_ILLUM_FRESNEL

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseTexture);        SAMPLER(sampler_BaseTexture);
            TEXTURE2D(_BumpMap);            SAMPLER(sampler_BumpMap);
            TEXTURE2D(_SpecMask);           SAMPLER(sampler_SpecMask);
            TEXTURE2D(_OpacityTexture);     SAMPLER(sampler_OpacityTexture);
            TEXTURE2D(_ReflectionTexLeft);  SAMPLER(sampler_ReflectionTexLeft);
            TEXTURE2D(_ReflectionTexRight); SAMPLER(sampler_ReflectionTexRight);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float4 uv0        : TEXCOORD2;
                float2 uv1        : TEXCOORD3;
                float4 screenPos  : TEXCOORD4;
                float3 ambient    : TEXCOORD5;
                float3 avgAmbient : TEXCOORD6;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = normalize(TransformObjectToWorldNormal(input.normalOS));
                o.positionWS = positionWS;
                o.normalWS = normalWS;
                o.positionCS = TransformWorldToHClip(positionWS);
                o.screenPos = ComputeScreenPos(o.positionCS);

                float3 uvSpacePos = (positionWS - _UVProjOffset.xyz) * BLOB_UNITS_PER_METER;
                o.uv0.xy = _UVScale * uvSpacePos.yz;
                o.uv0.wz = _UVScale * uvSpacePos.xz;
                o.uv1.xy = _UVScale * uvSpacePos.xy;

                o.ambient = SampleSHVertex(normalWS);
                o.avgAmbient = (SampleSH(float3(1, 0, 0)) + SampleSH(float3(-1, 0, 0)) +
                                SampleSH(float3(0, 1, 0)) + SampleSH(float3(0, -1, 0)) +
                                SampleSH(float3(0, 0, 1)) + SampleSH(float3(0, 0, -1))) / 6.0;
                return o;
            }

            float BlobLuminance(float3 colour)
            {
                return dot(colour, float3(0.3, 0.59, 0.11));
            }

            float3 ComputeTextureBlendWeights(float3 vWorldNormal)
            {
                float3 vBlendWeights = max((abs(vWorldNormal.xyz) - 0.2) * 7.0, 0.0);
                vBlendWeights /= dot(vBlendWeights, float3(1, 1, 1));
                return vBlendWeights;
            }

            #define BLENDED_TEX_FETCH_MAX(tex, uvA, uvB, uvC, w, st) \
                max(w.x * SAMPLE_TEXTURE2D(tex, sampler##tex, uvA * st.xy + st.zw), \
                max(w.y * SAMPLE_TEXTURE2D(tex, sampler##tex, uvB * st.xy + st.zw), \
                    w.z * SAMPLE_TEXTURE2D(tex, sampler##tex, uvC * st.xy + st.zw)))

            float3 BumpedToWorldNormal(float3 vBumpedNormal, float3 vVertexNormal, float3 vTangentDir)
            {
                float3x3 mTanToWorld;
                mTanToWorld[2] = vVertexNormal;
                mTanToWorld[0] = normalize(vTangentDir - dot(vTangentDir, vVertexNormal) * vVertexNormal);
                mTanToWorld[1] = cross(mTanToWorld[0], mTanToWorld[2]);
                return normalize(mul(vBumpedNormal, mTanToWorld));
            }

            float3 FetchBump(float2 uv)
            {
                return UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv * _BumpMap_ST.xy + _BumpMap_ST.zw));
            }

            void BlendedTexFetchNormal(float2 vUV0, float2 vUV1, float2 vUV2, float3 vBlendWeights, float3 vWorldNormal,
                                       out float2 vBumpedTSNormal, out float3 vBumpedWorldNormal, out float3 vFresnelWorldNormal)
            {
                float3 vNormalTS1 = FetchBump(vUV0);
                float3 vNormalTS2 = FetchBump(vUV1);
                float3 vNormalTS3 = FetchBump(vUV2);
                vBumpedTSNormal = vBlendWeights.x * vNormalTS1.xy + vBlendWeights.y * vNormalTS2.xy + vBlendWeights.z * vNormalTS3.xy;
                float3 vBumpedNormal1 = BumpedToWorldNormal(vNormalTS1, vWorldNormal, float3(0, 1, 0));
                float3 vBumpedNormal2 = BumpedToWorldNormal(vNormalTS2, vWorldNormal, float3(1, 0, 0));
                float3 vBumpedNormal3 = BumpedToWorldNormal(vNormalTS3, vWorldNormal, float3(1, 0, 0));
                vBumpedWorldNormal = vBlendWeights.x * vBumpedNormal1 + vBlendWeights.y * vBumpedNormal2 + vBlendWeights.z * vBumpedNormal3;
                float3 vBumpStrengthDir = vBumpedWorldNormal - dot(vBumpedWorldNormal, vWorldNormal) * vWorldNormal;
                vFresnelWorldNormal = normalize(vBumpedWorldNormal + (_FresnelBumpStrength - 1.0) * vBumpStrengthDir);
                vBumpedWorldNormal = normalize(vBumpedWorldNormal + (_BumpStrength - 1.0) * vBumpStrengthDir);
            }

            void ComputeOpacityAndFresnel(float2 vUV0, float2 vUV1, float2 vUV2, float3 vBlendWeights, float3 vEyeDir, float3 vWorldNormal,
                                          out float flSkinOpacity, out float flBlobOpacity, out float flFresnel)
            {
                flSkinOpacity = 1;
                #if defined(_OPACITY_TEXTURE)
                    flSkinOpacity = BLENDED_TEX_FETCH_MAX(_OpacityTexture, vUV0, vUV1, vUV2, vBlendWeights, _OpacityTexture_ST).x;
                #endif
                flFresnel = saturate(1.0 - dot(vEyeDir.xyz, vWorldNormal.xyz));
                float fTranslucentFresnel = lerp(_FresnelParams.x, _FresnelParams.y, pow(flFresnel, _FresnelParams.z));
                flSkinOpacity = max(flSkinOpacity, fTranslucentFresnel);
                flBlobOpacity = _BlobOpacity;
            }

            void AccumulateLight(Light light, float3 N, float3 V, inout float3 cDiffuse, inout float3 cSpec, inout float3 cSpec2, inout float3 cRim)
            {
                float3 color = light.color * (light.distanceAttenuation * light.shadowAttenuation);
                float3 L = light.direction;
                float NDotL = dot(N, L);
                float halfLambert = saturate(NDotL * 0.5 + 0.5);
                cDiffuse += color * (halfLambert * halfLambert);

                float3 vReflect = reflect(-V, N);
                float LdotR = saturate(dot(vReflect, L));
                float mask = saturate(NDotL);
                cSpec += pow(LdotR, _SpecExp) * mask * color;
                cRim += pow(LdotR, _RimLightExp) * mask * color;
                cSpec2 += pow(LdotR, _SpecExp2) * mask * color;
            }

            float3 SampleScreen(float2 uv)
            {
                if (unity_StereoEyeIndex == 0)
                    return SAMPLE_TEXTURE2D(_ReflectionTexLeft, sampler_ReflectionTexLeft, uv).rgb;
                return SAMPLE_TEXTURE2D(_ReflectionTexRight, sampler_ReflectionTexRight, uv).rgb;
            }

            float3 SampleBackgroundBlurred(float2 vBumpedTSNormal, float2 vScreenPos, float flCamDist, float flBlobOpacity)
            {
                static const float2 vPoissonOffset[8] = { float2( 0.3475f,  0.0042f), float2( 0.8806f,  0.3430f),
                                                          float2(-0.0041f, -0.6197f), float2( 0.0472f,  0.4964f),
                                                          float2(-0.3730f,  0.0874f), float2(-0.9217f, -0.3177f),
                                                          float2(-0.6289f,  0.7388f), float2( 0.5744f, -0.7741f) };
                float2 vScreenRes = float2(1600, 1200);
                float2 vInvScreenRes = 1.0 / vScreenRes;

                float flBlurRadius = flBlobOpacity * _InteriorRefractBlur * (vScreenRes.x / flCamDist);

                float flRefractStrength = flBlobOpacity * 80.0 * _InteriorRefractStrength / flCamDist;
                float2 vBackgroundUV = flRefractStrength * vBumpedTSNormal + vScreenPos;

                float3 cOut = 0;
                [unroll] for (int i = 0; i < 8; i++)
                {
                    cOut += 1.0 / 8.0 * SampleScreen(clamp(vBackgroundUV + flBlurRadius * vInvScreenRes.xy * vPoissonOffset[i], 0.001, 0.999));
                }
                return cOut;
            }

            float3 BlobInterior(float3 vWorldNormal, float2 vBumpedTSNormal, float3 vEyeDir, float2 vScreenPos,
                                float flCamDist, float flBlobOpacity, float3 cAvgAmbient)
            {
                float3 cBackground = SampleBackgroundBlurred(vBumpedTSNormal, vScreenPos, flCamDist, flBlobOpacity);
                float flLuminance = BlobLuminance(cBackground);
                cBackground *= 1.0 + _InteriorBackgroundBoost * flLuminance * flLuminance;

                float3 vRefract = normalize(-(vEyeDir + vWorldNormal));

                float3 cBackLight = SampleSH(vRefract);
                cBackLight = max(_InteriorAmbientScale * cAvgAmbient, _InteriorBackLightScale * cBackLight);
                cBackLight *= _InteriorColor.rgb;

                float flDistThroughBlob = max(0.0, _BlobThickness * saturate(dot(vEyeDir, vWorldNormal)));
                float flFogAtten = pow(2.0, -flDistThroughBlob * _InteriorFogStrength);
                flFogAtten = max(flFogAtten, 1.0 - _InteriorFogLimit);
                flFogAtten = lerp(1.0, flFogAtten, flBlobOpacity);

                return lerp(cBackLight, cBackground, flFogAtten);
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float2 vScreenPos = i.screenPos.xy / i.screenPos.w;
                float3 vEyeDir = GetCameraPositionWS() - i.positionWS;
                float flCamDist = max(length(vEyeDir), 1e-5);
                vEyeDir /= flCamDist;
                flCamDist *= BLOB_UNITS_PER_METER;

                float3 vWorldNormal = normalize(i.normalWS);
                float3 vBlendWeights = ComputeTextureBlendWeights(vWorldNormal);

                float2 uvA = i.uv0.xy;
                float2 uvB = i.uv0.wz;
                float2 uvC = i.uv1.xy;

                float4 cBase = BLENDED_TEX_FETCH_MAX(_BaseTexture, uvA, uvB, uvC, vBlendWeights, _BaseTexture_ST);
                float flSpecMask = BLENDED_TEX_FETCH_MAX(_SpecMask, uvA, uvB, uvC, vBlendWeights, _SpecMask_ST).x;
                cBase.rgb = lerp(cBase.rgb, BlobLuminance(cBase.rgb) * _BaseColorTint.rgb, cBase.a);

                float3 vBumpedWorldNormal, vFresnelWorldNormal;
                float2 vBumpedTSNormal;
                BlendedTexFetchNormal(uvA, i.uv0.zw, uvC, vBlendWeights, vWorldNormal, vBumpedTSNormal, vBumpedWorldNormal, vFresnelWorldNormal);

                float flSkinOpacity, flBlobOpacity, flFresnel;
                ComputeOpacityAndFresnel(uvA, uvB, uvC, vBlendWeights, vEyeDir, vFresnelWorldNormal, flSkinOpacity, flBlobOpacity, flFresnel);

                float3 cAmbient = i.ambient;

                float3 cDiffuse = 0, cSpec = 0, cSpec2 = 0, cRim = 0;
                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                AccumulateLight(mainLight, vBumpedWorldNormal, vEyeDir, cDiffuse, cSpec, cSpec2, cRim);

                #if defined(_ADDITIONAL_LIGHTS) || defined(_ADDITIONAL_LIGHTS_VERTEX)
                    InputData inputData = (InputData)0;
                    inputData.positionWS = i.positionWS;
                    inputData.normalWS = vBumpedWorldNormal;
                    inputData.viewDirectionWS = vEyeDir;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                    half4 shadowMask = half4(1, 1, 1, 1);
                    uint pixelLightCount = GetAdditionalLightsCount();
                    #if USE_FORWARD_PLUS
                        for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); lightIndex++)
                        {
                            FORWARD_PLUS_SUBTRACTIVE_LIGHT_CHECK
                            Light light = GetAdditionalLight(lightIndex, i.positionWS, shadowMask);
                            AccumulateLight(light, vBumpedWorldNormal, vEyeDir, cDiffuse, cSpec, cSpec2, cRim);
                        }
                    #endif
                    LIGHT_LOOP_BEGIN(pixelLightCount)
                        Light light = GetAdditionalLight(lightIndex, i.positionWS, shadowMask);
                        AccumulateLight(light, vBumpedWorldNormal, vEyeDir, cDiffuse, cSpec, cSpec2, cRim);
                    LIGHT_LOOP_END
                #endif
                cRim *= flFresnel * flFresnel * flFresnel * flFresnel;

                cDiffuse *= _DiffuseScale;
                cSpec *= _SpecScale;
                cSpec2 *= _SpecScale2;
                cRim *= _RimLightScale;

                #if defined(_SELF_ILLUM_FRESNEL)
                    float flSelfIllumFresnel = pow(saturate(dot(vEyeDir.xyz, vFresnelWorldNormal.xyz)), _SelfIllumFresnelParams.z);
                    flSelfIllumFresnel = (flSelfIllumFresnel * _SelfIllumFresnelParams.x) + _SelfIllumFresnelParams.y;
                    float3 cSelfIllumComponent = _SelfIllumTint.rgb * _SelfIllumFresnelParams.w;
                    cDiffuse.rgb = lerp(cDiffuse.rgb, cSelfIllumComponent.rgb, saturate(flSelfIllumFresnel));
                #endif

                float3 cOut;
                #if !defined(_INTERIOR_LAYER)
                    cOut = cBase.rgb * (cAmbient.rgb + cDiffuse.rgb) + flSpecMask * (cSpec + cSpec2) + cRim;
                #else
                    float3 cInterior = BlobInterior(vWorldNormal, vBumpedTSNormal, vEyeDir, vScreenPos, flCamDist, flBlobOpacity, i.avgAmbient);
                    cInterior += flBlobOpacity * flSpecMask * cSpec;
                    cOut = cBase.rgb * (cAmbient.rgb + cDiffuse.rgb) + flSpecMask * cSpec2 + cRim;
                    cOut = lerp(cInterior, cOut, flBlobOpacity * flSkinOpacity);
                #endif

                float flBaseLuminance = length(cBase.rgb);
                float flPulseLuminance = length(_PulseColor.rgb);
                cOut += sqrt(flSkinOpacity) * _GlowScale * flBaseLuminance * flPulseLuminance * _PulseColor.rgb;

                return half4(cOut, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings DepthVert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return o;
            }

            half DepthFrag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                return i.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthNormalsVert
            #pragma fragment DepthNormalsFrag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings DepthNormalsVert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }

            half4 DepthNormalsFrag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                return half4(NormalizeNormalPerPixel(i.normalWS), 0.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
