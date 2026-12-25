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
// URP port of Portal 2's paint blob shader (materialsystem/stdshaders/paintblob_vs20.fxc, paintblob_ps20b.fxc,
// paintblob_helper.cpp). The math runs in Source units (1 unit = 0.019 m) so every constant matches the original.
// Source reads the frame buffer through g_tScreen; here the background comes from VisualDisplacement, which renders
// one capture per eye into _ReflectionTexLeft / _ReflectionTexRight. Works with single pass instanced and multiview.
Shader "GPhys/PaintBlob"
{
    Properties
    {
        [MainTexture] _BaseTexture ("Base Texture ($basetexture)", 2D) = "white" {}
        [Normal] _BumpMap ("Normal Map ($normalmap)", 2D) = "bump" {}
        _SpecMask ("Spec Mask ($specmask)", 2D) = "white" {}
        _OpacityTexture ("Opacity Texture ($opacitytexture)", 2D) = "white" {}
        [Toggle(_OPACITY_TEXTURE)] _UseOpacityTexture ("Use Opacity Texture", Float) = 0
        [NoScaleOffset] _EnvMap ("Env Map ($envmap)", Cube) = "black" {}
        [Toggle(_PAINTBLOB_ENVMAP)] _UseEnvMap ("Use Env Map (otherwise the reflection probe)", Float) = 0

        _ReflectionTexLeft ("Screen Left", 2D) = "black" {}
        _ReflectionTexRight ("Screen Right", 2D) = "black" {}

        _BaseColorTint ("Base Color Tint ($basecolortint)", Color) = (1, 1, 1, 1)
        _FresnelParams ("Fresnel Params ($fresnelparams)", Vector) = (0.8, 1.0, 1.0, 0)
        [Toggle(_INTERIOR_LAYER)] _InteriorEnable ("Interior Layer ($interior)", Float) = 1
        _InteriorFogStrength ("Interior Fog Strength ($interior_fogstrength)", Float) = 0.06
        _InteriorBackgroundBoost ("Interior Background Boost ($interior_backgroundboost)", Float) = 7
        _InteriorAmbientScale ("Interior Ambient Scale ($interior_ambientscale)", Float) = 0.3
        _InteriorBackLightScale ("Interior Back Light Scale ($interior_backlightscale)", Float) = 0.3
        _InteriorRefractStrength ("Interior Refract Strength ($interior_refractstrength)", Float) = 0.015
        _DiffuseScale ("Diffuse Scale ($diffusescale)", Float) = 1
        _SpecExp ("Phong Exponent ($phongexponent)", Float) = 1
        _SpecScale ("Phong Boost ($phongboost)", Float) = 1
        _SpecExp2 ("Phong Exponent 2 ($phongexponent2)", Float) = 1
        _SpecScale2 ("Phong Boost 2 ($phongboost2)", Float) = 1
        _RimLightExp ("Rim Light Exponent ($rimlightexponent)", Float) = 1
        _RimLightScale ("Rim Light Boost ($rimlightboost)", Float) = 1
        _UVScale ("UV Scale per Source unit ($uvscale)", Float) = 0.02
        _UVProjOffset ("UV Projection Offset, meters ($uvprojoffset)", Vector) = (0, 0, 0, 0)
        _BumpStrength ("Bump Strength ($bumpstrength)", Float) = 1
        _FresnelBumpStrength ("Fresnel Bump Strength ($fresnelbumpstrength)", Float) = 1
        _EnvMapScale ("Env Map Scale (ENV_MAP_SCALE / 16)", Float) = 1
        _FakeSmoothness ("Fake Smoothness (cubemap gloss without a probe)", Float) = 0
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

        #define PAINTBLOB_UNITS_PER_METER 39.37007874

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseTexture_ST;
            float4 _BumpMap_ST;
            float4 _SpecMask_ST;
            float4 _OpacityTexture_ST;
            float4 _BaseColorTint;
            float4 _FresnelParams;
            float4 _UVProjOffset;
            float _InteriorFogStrength;
            float _InteriorBackgroundBoost;
            float _InteriorAmbientScale;
            float _InteriorBackLightScale;
            float _InteriorRefractStrength;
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
            float _EnvMapScale;
            float _FakeSmoothness;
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
            #pragma shader_feature_local _PAINTBLOB_ENVMAP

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
            TEXTURECUBE(_EnvMap);           SAMPLER(sampler_EnvMap);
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

                float3 uvSpacePos = (positionWS - _UVProjOffset.xyz) * PAINTBLOB_UNITS_PER_METER;
                o.uv0.xy = _UVScale * uvSpacePos.yz;
                o.uv0.wz = _UVScale * uvSpacePos.xz;
                o.uv1.xy = _UVScale * uvSpacePos.xy;

                o.ambient = SampleSHVertex(normalWS);
                o.avgAmbient = (SampleSH(float3(1, 0, 0)) + SampleSH(float3(-1, 0, 0)) +
                                SampleSH(float3(0, 1, 0)) + SampleSH(float3(0, -1, 0)) +
                                SampleSH(float3(0, 0, 1)) + SampleSH(float3(0, 0, -1))) / 6.0;
                return o;
            }

            float PaintBlobLuminance(float3 colour)
            {
                return dot(colour, float3(0.3, 0.59, 0.11));
            }

            float3 ComputeTextureBlendWeights(float3 vWorldNormal)
            {
                float3 vBlendWeights = max((abs(vWorldNormal.xyz) - 0.2) * 7.0, 0.0);
                vBlendWeights /= dot(vBlendWeights, float3(1, 1, 1));
                return vBlendWeights;
            }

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
                                          out float flSkinOpacity, out float flFresnel)
            {
                flSkinOpacity = 1;
                #if defined(_OPACITY_TEXTURE)
                    float4 st = _OpacityTexture_ST;
                    flSkinOpacity = vBlendWeights.x * SAMPLE_TEXTURE2D(_OpacityTexture, sampler_OpacityTexture, vUV0 * st.xy + st.zw).x +
                                    vBlendWeights.y * SAMPLE_TEXTURE2D(_OpacityTexture, sampler_OpacityTexture, vUV1 * st.xy + st.zw).x +
                                    vBlendWeights.z * SAMPLE_TEXTURE2D(_OpacityTexture, sampler_OpacityTexture, vUV2 * st.xy + st.zw).x;
                #endif
                flFresnel = saturate(1.0 - dot(vEyeDir.xyz, vWorldNormal.xyz));
                float fTranslucentFresnel = lerp(_FresnelParams.x, _FresnelParams.y, pow(flFresnel, _FresnelParams.z));
                flSkinOpacity *= fTranslucentFresnel;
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

            float3 IceInterior(float3 vWorldNormal, float2 vBumpedTSNormal, float3 vEyeDir, float flFresnel,
                               float2 vScreenPos, float flCamDist, float3 cAvgAmbient)
            {
                float flRefractStrength = (2.0f - flFresnel) * 80.0 * _InteriorRefractStrength / flCamDist;
                float2 vBackgroundUV = clamp(flRefractStrength * vBumpedTSNormal + vScreenPos, 0.001, 0.999);
                float3 cBackground = SampleScreen(vBackgroundUV);

                float flLuminance = PaintBlobLuminance(cBackground);
                cBackground *= 1.0 + _InteriorBackgroundBoost * flLuminance * flLuminance;

                float3 vRefract = normalize(-(vEyeDir + vWorldNormal));

                float3 cBackLight = SampleSH(vRefract);
                float3 cAvgLight = cAvgAmbient;
                cBackLight = max(_InteriorAmbientScale * cAvgLight, _InteriorBackLightScale * cBackLight);

                float flRimEffect = saturate(dot(vEyeDir, vWorldNormal));
                return lerp(cBackLight, cBackground, sqrt(flRimEffect));
            }

            float3 SampleEnvironment(float3 vViewDirReflected)
            {
                #if defined(_PAINTBLOB_ENVMAP)
                    return SAMPLE_TEXTURECUBE(_EnvMap, sampler_EnvMap, vViewDirReflected).rgb;
                #else
                    float4 encoded = SAMPLE_TEXTURECUBE_LOD(unity_SpecCube0, samplerunity_SpecCube0, vViewDirReflected, 0);
                    return DecodeHDREnvironment(encoded, unity_SpecCube0_HDR);
                #endif
            }

            float3 FakeEnvironment(float3 r, float3 vLightDir)
            {
                float up = r.y * 0.5 + 0.5;
                float3 sky = lerp(float3(0.10, 0.11, 0.13), float3(0.95, 0.98, 1.05), pow(saturate(up), 1.6));
                float3 floorBounce = float3(0.30, 0.28, 0.26) * saturate(-r.y);
                float sun = pow(saturate(dot(r, vLightDir)), 40.0) * 2.5;
                return sky + floorBounce + sun;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float2 vScreenPos = i.screenPos.xy / i.screenPos.w;
                float3 vEyeDir = GetCameraPositionWS() - i.positionWS;
                float flCamDist = max(length(vEyeDir), 1e-5);
                vEyeDir /= flCamDist;
                flCamDist *= PAINTBLOB_UNITS_PER_METER;

                float3 vWorldNormal = normalize(i.normalWS);
                float3 vBlendWeights = ComputeTextureBlendWeights(vWorldNormal);

                float2 uvA = i.uv0.xy;
                float2 uvB = i.uv0.wz;
                float2 uvC = i.uv1.xy;

                float4 stBase = _BaseTexture_ST;
                float4 cBase = vBlendWeights.x * SAMPLE_TEXTURE2D(_BaseTexture, sampler_BaseTexture, uvA * stBase.xy + stBase.zw) +
                               vBlendWeights.y * SAMPLE_TEXTURE2D(_BaseTexture, sampler_BaseTexture, uvB * stBase.xy + stBase.zw) +
                               vBlendWeights.z * SAMPLE_TEXTURE2D(_BaseTexture, sampler_BaseTexture, uvC * stBase.xy + stBase.zw);
                cBase.rgb *= _BaseColorTint.rgb;
                float4 stSpec = _SpecMask_ST;
                float flSpecMask = vBlendWeights.x * SAMPLE_TEXTURE2D(_SpecMask, sampler_SpecMask, uvA * stSpec.xy + stSpec.zw).x +
                                   vBlendWeights.y * SAMPLE_TEXTURE2D(_SpecMask, sampler_SpecMask, uvB * stSpec.xy + stSpec.zw).x +
                                   vBlendWeights.z * SAMPLE_TEXTURE2D(_SpecMask, sampler_SpecMask, uvC * stSpec.xy + stSpec.zw).x;

                float3 vBumpedWorldNormal, vFresnelWorldNormal;
                float2 vBumpedTSNormal;
                BlendedTexFetchNormal(uvA, i.uv0.zw, uvC, vBlendWeights, vWorldNormal, vBumpedTSNormal, vBumpedWorldNormal, vFresnelWorldNormal);

                float flSkinOpacity, flFresnel;
                ComputeOpacityAndFresnel(uvA, uvB, uvC, vBlendWeights, vEyeDir, vFresnelWorldNormal, flSkinOpacity, flFresnel);

                float3 cAmbient = i.ambient;
                float3 cAvgAmbient = i.avgAmbient;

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

                float3 vViewDirReflected = reflect(-vEyeDir, vBumpedWorldNormal);
                float3 cEnvSample = SampleEnvironment(vViewDirReflected);
                float flEnvFresnel = flFresnel;
                if (_FakeSmoothness > 0.0)
                {
                    cEnvSample += _FakeSmoothness * FakeEnvironment(vViewDirReflected, mainLight.direction);
                    flEnvFresnel = max(flFresnel, 0.22 * _FakeSmoothness);
                }
                float3 cEnvironment = flEnvFresnel * 0.67f * cEnvSample * _EnvMapScale;
                cEnvironment *= (1.0f + cAmbient.rgb + cDiffuse.rgb);

                cDiffuse *= _DiffuseScale;
                cSpec *= _SpecScale;
                cSpec2 *= _SpecScale2;
                cRim *= _RimLightScale;

                cDiffuse.rgb = (cDiffuse.rgb * 0.82f) + 0.04f;
                cDiffuse.rgb *= float3(0.8, 0.85, 1.0);

                float3 cOut;
                #if !defined(_INTERIOR_LAYER)
                    cOut = cBase.rgb * (cAmbient.rgb + cDiffuse.rgb) + flSpecMask * (cSpec + cSpec2) + cRim + cEnvironment;
                #else
                    float3 cExterior = cBase.rgb * (cAmbient.rgb + cDiffuse.rgb) + flSpecMask * (cSpec2 + cRim);
                    float3 cInterior = IceInterior(vWorldNormal, vBumpedTSNormal, vEyeDir, flFresnel, vScreenPos, flCamDist, cAvgAmbient);
                    cInterior *= cBase.rgb;
                    cInterior += cSpec + cEnvironment;
                    cOut = lerp(cInterior, cExterior, flSkinOpacity);
                #endif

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
