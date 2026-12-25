// Security monitor screen for the Be The Monster maps: shows a low resolution security camera feed in black
// and white with a curved CRT face, scanlines, grain, a slow rolling bar, tracking jitter and glass glare.
Shader "GPhys/SecurityMonitor"
{
    Properties
    {
        _MainTex("Feed", 2D) = "black" {}
        _Seed("Seed", Float) = 0
        _Brightness("Brightness", Float) = 1.25
        _Static("Static", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" "RenderType" = "Opaque" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_point_clamp);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_TexelSize;
                float _Seed, _Brightness, _Static;
            CBUFFER_END

            struct Attributes
            {
                float3 position : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.position = TransformObjectToHClip(input.position);
                output.uv = input.uv;
                return output;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float t = _Time.y + _Seed * 17.31;
                float2 centered = input.uv * 2 - 1;
                float2 curved = centered * (1 + dot(centered, centered) * float2(.035, .05));
                float2 uv = curved * .5 + .5;
                float inside = step(0, uv.x) * step(uv.x, 1) * step(0, uv.y) * step(uv.y, 1);

                float band = frac(t * .07);
                float slip = smoothstep(.04, 0, abs(uv.y - band)) * (Hash(float2(floor(t * 12), _Seed)) - .5) * .02;
                float jitter = (Hash(float2(floor(uv.y * 120), floor(t * 24))) - .5) * .0025;
                float3 feed = SAMPLE_TEXTURE2D(_MainTex, sampler_point_clamp, uv + float2(slip + jitter, 0)).rgb;

                float luma = dot(feed, float3(.299, .587, .114));
                luma = saturate((luma - .02) * 1.35);
                luma = pow(luma, .85);

                float grain = Hash(uv * 371 + frac(t * 3.7)) - .5;
                float noise = lerp(grain * .09, grain * .9 + .1, _Static);
                float scan = .82 + .18 * sin(uv.y * 3.14159 * 2 * 120);
                float roll = 1 - .07 * smoothstep(.1, 0, abs(frac(uv.y - t * .11) - .5) - .38);
                float flicker = .97 + .03 * sin(t * 61.0);
                float vignette = saturate(1 - dot(centered * float2(.55, .7), centered * float2(.55, .7)));

                float value = (luma + noise) * scan * roll * flicker * vignette;
                float3 color = value * float3(.93, 1, .95) * _Brightness;
                color += float3(.012, .016, .014) * vignette;
                float glare = smoothstep(.55, 0, length(input.uv - float2(.24, .82))) * .06;
                color += glare;
                return float4(color * inside + glare * (1 - inside) * .5, 1);
            }
            ENDHLSL
        }
    }
}
