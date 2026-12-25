Shader "GPhys/GoldSrc Sky Brush"
{
    Properties
    {
        _North ("Back", 2D) = "gray" {}
        _South ("Front", 2D) = "gray" {}
        _East ("Right", 2D) = "gray" {}
        _West ("Left", 2D) = "gray" {}
        _Up ("Up", 2D) = "gray" {}
        _Down ("Down", 2D) = "gray" {}
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" "RenderType" = "Opaque" }
        Pass
        {
            Name "GoldSrcSky"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Cull Back
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_North); SAMPLER(sampler_North);
            TEXTURE2D(_South); SAMPLER(sampler_South);
            TEXTURE2D(_East); SAMPLER(sampler_East);
            TEXTURE2D(_West); SAMPLER(sampler_West);
            TEXTURE2D(_Up); SAMPLER(sampler_Up);
            TEXTURE2D(_Down); SAMPLER(sampler_Down);

            struct Attributes
            {
                float3 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionWS = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 ray = unity_OrthoParams.w > 0.5 ? -UNITY_MATRIX_V[2].xyz
                    : input.positionWS - GetCameraPositionWS();
                float3 axis = abs(ray);
                if (axis.z >= max(axis.x, axis.y))
                {
                    float2 p = float2(ray.z >= 0 ? ray.x : -ray.x, ray.y) / axis.z * 0.5 + 0.5;
                    if (ray.z >= 0) return SAMPLE_TEXTURE2D(_North, sampler_North, p);
                    return SAMPLE_TEXTURE2D(_South, sampler_South, p);
                }
                if (axis.x >= axis.y)
                {
                    float2 p = float2(ray.x >= 0 ? -ray.z : ray.z, ray.y) / axis.x * 0.5 + 0.5;
                    if (ray.x >= 0) return SAMPLE_TEXTURE2D(_East, sampler_East, p);
                    return SAMPLE_TEXTURE2D(_West, sampler_West, p);
                }
                float2 p = float2(ray.x, ray.y >= 0 ? -ray.z : ray.z) / axis.y * 0.5 + 0.5;
                if (ray.y >= 0) return SAMPLE_TEXTURE2D(_Up, sampler_Up, p);
                return SAMPLE_TEXTURE2D(_Down, sampler_Down, p);
            }
            ENDHLSL
        }
    }
}
