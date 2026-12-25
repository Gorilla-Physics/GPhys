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

// Portal 2 surface paint as a standalone overlay: a port of lightmappedpaint_ps2x.fxc (THICKPAINT path, without the bubble layers).
// The paintmap ($painttexture in the source, one byte per lightmap luxel) is a texture in the shell mesh's UV space whose rgb holds
// the paint colour premultiplied by its coverage and whose alpha is the accumulated coverage (see PaintMapReceiver, the port of
// CPaintTextureData). The shader samples it exactly like the source, blends in the splat normal map (splatnormal_default) to
// get the bumpy, thick edge, and shades the paint with diffuse lighting and a fake-smooth cubemap specular. The 0.30 - 0.55
// alpha edge falloff is wider than the source's 0.40 - 0.45, and _PaintOpacity is below 1, so the gel reads as see-through
// paint rather than a solid sticker. The shell is drawn over the geometry, so the world materials never need a paint variant.
Shader "GPhys/PaintMapDecal"
{
    Properties
    {
        [NoScaleOffset] _PaintMap ("Paint Map ($painttexture)", 2D) = "black" {}
        [NoScaleOffset] _SplatNormalMap ("Splat Normal Map (paint/splatnormal_default)", 2D) = "bump" {}
        _SplatTiling ("Splat Tiling (paintCoord * 40 in the source)", Float) = 40
        _ThickPaint ("Thick Paint ($thickpaint)", Float) = 1
        _EnvMapScale ("Env Map Scale", Float) = 0.12
        _FakeSmoothness ("Fake Smoothness", Float) = 1
        _PaintOpacity ("Paint Opacity", Range(0, 1)) = 0.8
        [Toggle] _ProjectedSplat ("Projected Splat", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent-50"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode" = "UniversalForward" }

            Cull Back
            ZWrite Off
            ZTest LEqual
            Offset -2, -2
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _SplatTiling;
                float _ThickPaint;
                float _EnvMapScale;
                float _FakeSmoothness;
                float _PaintOpacity;
                float _ProjectedSplat;
            CBUFFER_END

            TEXTURE2D(_PaintMap);       SAMPLER(sampler_PaintMap);
            TEXTURE2D(_SplatNormalMap); SAMPLER(sampler_SplatNormalMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
                float4 color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float4 tangentWS  : TEXCOORD2;
                float2 paintCoord : TEXCOORD3;
                float4 color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs positions = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normals = GetVertexNormalInputs(input.normalOS, input.tangentOS);
                o.positionCS = positions.positionCS;
                o.positionWS = positions.positionWS;
                o.normalWS = normals.normalWS;
                o.tangentWS = float4(normals.tangentWS, input.tangentOS.w * GetOddNegativeScale());
                o.paintCoord = input.uv;
                o.color = input.color;
                return o;
            }

            float3 SrgbGammaToLinearPaint(float3 c)
            {
                return pow(max(c, 0.0), 2.2);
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

                float3 worldPos = i.positionWS;
                float3 vNormal = normalize(i.normalWS);
                float3 vTangent = normalize(i.tangentWS.xyz);
                float3 vBinormal = cross(vNormal, vTangent) * i.tangentWS.w;
                float3x3 tangentTranspose = float3x3(vTangent, vBinormal, vNormal);
                float3 worldVertToEye = GetCameraPositionWS() - worldPos;
                float3 eyeVect = normalize(worldVertToEye);

                float2 paintCoord = i.paintCoord;
                float4 paintTexel = SAMPLE_TEXTURE2D(_PaintMap, sampler_PaintMap, paintCoord);
                float4 paintColor = float4(paintTexel.rgb / max(paintTexel.a, 0.02), paintTexel.a);
                if (_ProjectedSplat > 0.5)
                    paintColor = float4(i.color.rgb, paintTexel.a * i.color.a);

                float2 coords = paintCoord * _SplatTiling;

                clip(paintColor.a - 0.01);

                float3 fvViewDirectionTs = normalize(mul(tangentTranspose, worldVertToEye));
                float4 fvSplats = SAMPLE_TEXTURE2D(_SplatNormalMap, sampler_SplatNormalMap, coords);
                float3 fvNormalTs = float3(0, 0, 1);

                float alpha = (paintColor.a + fvSplats.a) * 0.5;
                float fPaintThickness = smoothstep(0.34, 0.63, alpha);
                float4 cMixedPaint = paintColor;

                if (_ThickPaint > 0.5)
                {
                    float4 fvSplatsPushed = SAMPLE_TEXTURE2D(_SplatNormalMap, sampler_SplatNormalMap, coords + fvViewDirectionTs.xy * fvSplats.a * 0.01);
                    float bumpedPaintArea = smoothstep(0.6, 0.3, alpha);
                    bumpedPaintArea *= fPaintThickness;
                    fvNormalTs = fvSplatsPushed.xyz * 2.0 - 1.0;
                    fvNormalTs.xy *= lerp(0.1, 4.0, bumpedPaintArea);
                    fvNormalTs = normalize(fvNormalTs);
                    float2 distorted = paintCoord + (0.003 - 0.006 * alpha);
                    float4 distortedTexel = SAMPLE_TEXTURE2D(_PaintMap, sampler_PaintMap, distorted);
                    float4 distortedPaint = float4(distortedTexel.rgb / max(distortedTexel.a, 0.02), distortedTexel.a);
                    cMixedPaint = _ProjectedSplat > 0.5 ? paintColor : distortedPaint;
                    cMixedPaint.rgb = lerp(paintColor.rgb, cMixedPaint.rgb, smoothstep(0.9, 1.0, cMixedPaint.a));
                }
                else
                {
                    fvNormalTs = normalize(fvSplats.xyz * 2.0 - 1.0);
                }

                cMixedPaint.rgb = SrgbGammaToLinearPaint(cMixedPaint.rgb);

                float3 vNormalWs = normalize(mul(fvNormalTs, tangentTranspose));

                float3 diffuseLighting = SampleSH(vNormalWs);
                float4 shadowCoord = TransformWorldToShadowCoord(worldPos);
                Light mainLight = GetMainLight(shadowCoord);
                diffuseLighting += mainLight.color * mainLight.distanceAttenuation * mainLight.shadowAttenuation * saturate(dot(vNormalWs, mainLight.direction));
                #if defined(_ADDITIONAL_LIGHTS)
                    half4 shadowMask = half4(1, 1, 1, 1);
                    uint pixelLightCount = GetAdditionalLightsCount();
                    #if USE_FORWARD_PLUS
                        for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); lightIndex++)
                        {
                            FORWARD_PLUS_SUBTRACTIVE_LIGHT_CHECK
                            Light light = GetAdditionalLight(lightIndex, worldPos, shadowMask);
                            diffuseLighting += light.color * light.distanceAttenuation * light.shadowAttenuation * saturate(dot(vNormalWs, light.direction));
                        }
                    #endif
                    LIGHT_LOOP_BEGIN(pixelLightCount)
                        Light light = GetAdditionalLight(lightIndex, worldPos, shadowMask);
                        diffuseLighting += light.color * light.distanceAttenuation * light.shadowAttenuation * saturate(dot(vNormalWs, light.direction));
                    LIGHT_LOOP_END
                #endif
                float3 diffuseComponent = diffuseLighting;

                float fLum = dot(cMixedPaint.rgb, float3(0.299, 0.587, 0.114)) * 0.5;
                float3 cPaint = lerp(float3(fLum, fLum, fLum), cMixedPaint.rgb, fPaintThickness);

                float fresnel = saturate(dot(vNormalWs, eyeVect));
                float3 reflectVect = reflect(-eyeVect, vNormalWs);
                float4 encoded = SAMPLE_TEXTURECUBE_LOD(unity_SpecCube0, samplerunity_SpecCube0, reflectVect, 0);
                float3 envmap = DecodeHDREnvironment(encoded, unity_SpecCube0_HDR);
                envmap += _FakeSmoothness * FakeEnvironment(reflectVect, mainLight.direction);
                float3 specularLighting = _EnvMapScale * envmap * (1.5 - fresnel) * 0.67;
                specularLighting *= (1.0 + diffuseComponent);

                alpha = smoothstep(0.30, 0.55, alpha);
                if (_ProjectedSplat > 0.5) alpha = paintColor.a;
                alpha *= _PaintOpacity;

                float3 fvTotalDiffuse = ((diffuseComponent * 0.82) + 0.04) * cPaint;
                fvTotalDiffuse *= float3(0.8, 0.85, 1.0);
                float3 result = fvTotalDiffuse + specularLighting;
                return half4(result, alpha);
            }
            ENDHLSL
        }
    }
}
