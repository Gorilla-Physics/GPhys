Shader "GPhys/SourceDetail"
{
    Properties
    {
        _BaseMap("Detail sheet", 2D) = "white" {}
        _DetailDistances("Squared fade distances", Vector) = (231.04,519.84,0,0)
        _SourceFog("Fog range", Vector) = (0,1,0,0)
        _FogPrimary("Fog color", Vector) = (0,0,0,0)
        _FogSecondary("Secondary fog color", Vector) = (0,0,0,0)
        _FogDirection("Fog direction", Vector) = (0,0,1,0)
        _SourceSkyDepthBias("Sky depth", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" "RenderType" = "TransparentCutout" }
        Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _DetailDistances, _SourceFog, _FogPrimary, _FogSecondary, _FogDirection;
                float _SourceSkyDepthBias;
            CBUFFER_END

            struct Input
            {
                float3 anchor : POSITION;
                float3 up : NORMAL;
                float4 right : TANGENT;
                float2 uv : TEXCOORD0;
                float4 offset : TEXCOORD1;
                float4 light : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Output
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 light : COLOR;
                float3 view : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Output Vert(Input i)
            {
                Output o;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 anchor = TransformObjectToWorld(i.anchor);
                float3 view = GetCameraPositionWS() - anchor;
                float d2 = dot(view, view);
                float3 right = TransformObjectToWorldDir(i.right.xyz);
                float3 up = TransformObjectToWorldDir(i.up);
                if (i.offset.z > .5 && dot(view.xz, view.xz) > .000001)
                {
                    right = normalize(cross(float3(0,1,0), view));
                    up = i.offset.z > 1.5 ? float3(0,1,0) : normalize(cross(view, right));
                }
                float3 world = anchor + i.offset.x * right + i.offset.y * up;
                o.position = TransformWorldToHClip(world);
                o.uv = i.uv;
                o.light = half4(i.light.rgb, saturate((_DetailDistances.y - d2) / max(.001, _DetailDistances.y - _DetailDistances.x)));
                o.view = view;
                return o;
            }

            half4 Frag(Output i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half4 texel = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                float threshold = frac(52.982 * frac(dot(floor(i.position.xy), float2(.06711,.00584))));
                clip(min(texel.a - .45, i.light.a - threshold - .0001));
                float fog = min(saturate((length(i.view) - _SourceFog.x) / max(.001, _SourceFog.y - _SourceFog.x)), _SourceFog.z);
                float blend = saturate(.5 - .5 * dot(normalize(i.view), _FogDirection.xyz));
                float3 tint = lerp(_FogPrimary.rgb, _FogSecondary.rgb, _SourceFog.w * (1 - blend));
                return half4(lerp(texel.rgb * i.light.rgb, tint, fog), 1);
            }
            ENDHLSL
        }
    }
}
