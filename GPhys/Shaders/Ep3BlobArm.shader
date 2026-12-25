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
// URP port of the Episode 3 blob armature shader (materialsystem/stdshaders/blob_arm_vs20.fxc, blob_arm_ps20b.fxc),
// the "arms" inside the blob that branch out from its brain (models/blob/blob_inner_arms).
// Ep3BlobSimulation evaluates the Bezier arm segments on the CPU (C_NPC_Blob::DrawArmature fed the cage to the
// vertex shader instead); this shader still does the camera facing quad expansion per eye, so it works in VR.
// Vertex layout: position = point on the arm, normal = arm tangent,
//   uv0 = (unused; v: 0/1 across; width: 1 at the brain falling to 0 at the tip; pulse position),
//   color = pulse color.
Shader "GPhys/Ep3BlobArm"
{
    Properties
    {
        [MainTexture] _BaseTexture ("Base Texture ($basetexture)", 2D) = "white" {}
        _ArmColorTint ("Arm Color Tint ($armcolortint)", Color) = (1, 1, 1, 1)
        _ArmWidthParams ("Arm Width exp, scale, bias, unused ($armwidthexp, $armwidthscale, $armwidthbias)", Vector) = (1, 1, 0, 0)
        _UVScale ("UV Scale ($uvscale)", Float) = 0.02
        _SelfIllumFresnelParams ("Self Illum Fresnel scale, bias, exp, brightness", Vector) = (0, 0, 1, 0)
        _SelfIllumTint ("Self Illum Tint", Color) = (1, 1, 1, 1)
        _ArmEmission ("Arm Emission (self lit part of the arm color)", Float) = 0.3
        _ArmFade ("Arm Fade (0 when the blob has melted)", Float) = 1
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        #define BLOB_METERS_PER_UNIT 0.019

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseTexture_ST;
            float4 _ArmColorTint;
            float4 _ArmWidthParams;
            float4 _SelfIllumFresnelParams;
            float4 _SelfIllumTint;
            float _UVScale;
            float _ArmEmission;
            float _ArmFade;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 tangentOS  : NORMAL;
            float4 arm        : TEXCOORD0;
            float4 color      : COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        float3 ExpandArm(Attributes input, out float3 vWorldTan, out float3 vSpan, out float3 vNormal)
        {
            float3 vWorldPos = TransformObjectToWorld(input.positionOS.xyz);
            vWorldTan = normalize(TransformObjectToWorldDir(input.tangentOS));
            float flDistAlongArm = saturate(input.arm.z);
            float flWidthScale = _ArmWidthParams.y + input.arm.w * 0.5;
            float flWidth = _ArmWidthParams.z + flWidthScale * pow(flDistAlongArm, _ArmWidthParams.x);
            flWidth = max(flWidth, 0.0) * _ArmFade * BLOB_METERS_PER_UNIT;
            float3 vView = normalize(GetCameraPositionWS() - vWorldPos);
            vSpan = normalize(cross(vView, vWorldTan));
            vWorldPos += vSpan * flWidth * 2.0 * (input.arm.y - 0.5);
            vNormal = normalize(vView - dot(vView, vWorldTan) * vWorldTan);
            return vWorldPos;
        }
        ENDHLSL

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode" = "UniversalForward" }

            Cull Off
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseTexture); SAMPLER(sampler_BaseTexture);

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
                float3 tangentWS  : TEXCOORD1;
                float3 binormalWS : TEXCOORD2;
                float3 positionWS : TEXCOORD3;
                float3 uv         : TEXCOORD4;
                float4 color      : TEXCOORD5;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 tangent, span, normal;
                float3 positionWS = ExpandArm(input, tangent, span, normal);
                o.positionWS = positionWS;
                o.positionCS = TransformWorldToHClip(positionWS);
                o.normalWS = normal;
                o.tangentWS = tangent;
                o.binormalWS = span;
                o.uv = float3(1.0 - saturate(input.arm.z), input.arm.y, 0);
                o.color = float4(input.color.rgb, input.arm.w);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 uvTex = float2(i.uv.x * _UVScale, i.uv.y);
                float4 cBase = SAMPLE_TEXTURE2D(_BaseTexture, sampler_BaseTexture, uvTex * _BaseTexture_ST.xy + _BaseTexture_ST.zw);

                float3 vNormalTS = float3(0, (2 * i.uv.y - 1) * 3.0, 1.0);
                float3x3 mTan;
                mTan[0] = normalize(i.tangentWS);
                mTan[1] = normalize(i.binormalWS);
                mTan[2] = normalize(i.normalWS);
                float3 vNormal = normalize(mul(vNormalTS, mTan));
                float3 vView = normalize(GetCameraPositionWS() - i.positionWS);

                float3 cDiffuse = SampleSH(vNormal);
                float flSelfIllumFresnel = (pow(saturate(dot(vView, vNormal)), _SelfIllumFresnelParams.z) * _SelfIllumFresnelParams.x) + _SelfIllumFresnelParams.y;
                cDiffuse = lerp(cDiffuse, _SelfIllumTint.rgb * _SelfIllumFresnelParams.w, saturate(flSelfIllumFresnel));

                float3 cOut = lerp(0.55, 1.0, i.uv.x) * cDiffuse * _ArmColorTint.rgb * cBase.rgb;

                float flPulseWidth = 0.4;
                float t = saturate((i.uv.x - i.color.a) / -flPulseWidth);
                float flPulse = t * t * (3.0 - 2.0 * t);
                flPulse *= 1.0 - flPulse;
                cOut = lerp(cOut, 3.0 * i.color.rgb, flPulse);
                cOut += _ArmEmission * _ArmColorTint.rgb;
                clip((1.0 - abs(2.0 * i.uv.y - 1.0)) - 0.12);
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
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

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
                float3 tangent, span, normal;
                o.positionCS = TransformWorldToHClip(ExpandArm(input, tangent, span, normal));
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
    }
    FallBack Off
}
