Shader "Hidden/GPhys/SourceHDR"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Cull Off ZWrite Off ZTest Always

            HLSLPROGRAM
            #pragma target 3.5
            #pragma multi_compile_instancing
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float _SourceExposure;
            float _SourceBloom;

            float3 Highlights(float2 uv)
            {
                return max(SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv).rgb * _SourceExposure - 1.0, 0.0);
            }

            float4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                float4 source = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);
                float2 stepSize = _BlitTexture_TexelSize.xy * 3.0;
                float3 glow = Highlights(uv + float2(stepSize.x, 0)) + Highlights(uv - float2(stepSize.x, 0))
                    + Highlights(uv + float2(0, stepSize.y)) + Highlights(uv - float2(0, stepSize.y));
                float3 color = max(source.rgb * _SourceExposure + min(glow * (0.035 * _SourceBloom), 0.35), 0.0);
                float peak = max(color.r, max(color.g, color.b));
                float mapped = 0.8 + 0.2 * (1.0 - exp(-max(peak - 0.8, 0.0) * 5.0));
                color *= peak > 0.8 ? mapped / peak : 1.0;
                return float4(color, source.a);
            }
            ENDHLSL
        }
        Pass
        {
            Cull Off ZWrite Off ZTest Always

            HLSLPROGRAM
            #pragma target 3.5
            #pragma multi_compile_instancing
            #pragma vertex Vert
            #pragma fragment Meter
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float Meter(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = lerp(0.15, 0.85, input.texcoord);
                float3 scene = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv).rgb;
                return log2(clamp(dot(scene, float3(0.2126, 0.7152, 0.0722)), 0.0001, 64.0));
            }
            ENDHLSL
        }
    }
}
