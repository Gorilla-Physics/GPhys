Shader "GPhys/SourceSkybox"
{
    Properties
    {
        _RightTex("Right", 2D) = "black" {}
        _LeftTex("Left", 2D) = "black" {}
        _FrontTex("Front", 2D) = "black" {}
        _BackTex("Back", 2D) = "black" {}
        _UpTex("Up", 2D) = "black" {}
        _DownTex("Down", 2D) = "black" {}
        [HideInInspector] _RightTexU("Right U", Vector) = (1,0,0,0)
        [HideInInspector] _RightTexV("Right V", Vector) = (0,1,0,0)
        [HideInInspector] _LeftTexU("Left U", Vector) = (1,0,0,0)
        [HideInInspector] _LeftTexV("Left V", Vector) = (0,1,0,0)
        [HideInInspector] _FrontTexU("Front U", Vector) = (1,0,0,0)
        [HideInInspector] _FrontTexV("Front V", Vector) = (0,1,0,0)
        [HideInInspector] _BackTexU("Back U", Vector) = (1,0,0,0)
        [HideInInspector] _BackTexV("Back V", Vector) = (0,1,0,0)
        [HideInInspector] _UpTexU("Up U", Vector) = (1,0,0,0)
        [HideInInspector] _UpTexV("Up V", Vector) = (0,1,0,0)
        [HideInInspector] _DownTexU("Down U", Vector) = (1,0,0,0)
        [HideInInspector] _DownTexV("Down V", Vector) = (0,1,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Background" "RenderType" = "Background" }
        Pass
        {
            Cull Off ZWrite Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_RightTex); TEXTURE2D(_LeftTex);
            TEXTURE2D(_FrontTex); TEXTURE2D(_BackTex);
            TEXTURE2D(_UpTex); TEXTURE2D(_DownTex);
            SAMPLER(sampler_SkyLinearClamp);
            // proper properties, loose arrays go missing whenever the material gets rebuilt.
            CBUFFER_START(UnityPerMaterial)
                float4 _RightTexU, _RightTexV;
                float4 _LeftTexU, _LeftTexV;
                float4 _FrontTexU, _FrontTexV;
                float4 _BackTexU, _BackTexV;
                float4 _UpTexU, _UpTexV;
                float4 _DownTexU, _DownTexV;
            CBUFFER_END

            float2 FaceUV(float2 signedUV, float4 u, float4 v)
            {
                float3 uv = float3(signedUV * .5 + .5, 1);
                return float2(dot(u.xyz, uv), dot(v.xyz, uv));
            }

            struct Attributes
            {
                float3 position : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 direction : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.position = TransformObjectToHClip(input.position);
                output.position.z = UNITY_RAW_FAR_CLIP_VALUE * output.position.w;
                output.direction = input.position;
                return output;
            }
            float4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 dir = input.direction;
                float3 axis = abs(dir);
                float major = max(axis.x, max(axis.y, axis.z));
                float3 weight = saturate((axis / major - .99) * 100);
                float4 color = 0;
                if (weight.x > 0)
                {
                    float2 uv = FaceUV(float2(dir.x > 0 ? -dir.z : dir.z, -dir.y) / axis.x,
                        dir.x > 0 ? _RightTexU : _LeftTexU, dir.x > 0 ? _RightTexV : _LeftTexV);
                    color += weight.x * (dir.x > 0 ? SAMPLE_TEXTURE2D(_RightTex, sampler_SkyLinearClamp, uv) :
                        SAMPLE_TEXTURE2D(_LeftTex, sampler_SkyLinearClamp, uv));
                }
                if (weight.z > 0)
                {
                    float2 uv = FaceUV(float2(dir.z > 0 ? dir.x : -dir.x, -dir.y) / axis.z,
                        dir.z > 0 ? _FrontTexU : _BackTexU, dir.z > 0 ? _FrontTexV : _BackTexV);
                    color += weight.z * (dir.z > 0 ? SAMPLE_TEXTURE2D(_FrontTex, sampler_SkyLinearClamp, uv) :
                        SAMPLE_TEXTURE2D(_BackTex, sampler_SkyLinearClamp, uv));
                }
                if (weight.y > 0)
                {
                    float2 uv = FaceUV(float2(-dir.z, dir.y > 0 ? dir.x : -dir.x) / axis.y,
                        dir.y > 0 ? _UpTexU : _DownTexU, dir.y > 0 ? _UpTexV : _DownTexV);
                    color += weight.y * (dir.y > 0 ? SAMPLE_TEXTURE2D(_UpTex, sampler_SkyLinearClamp, uv) :
                        SAMPLE_TEXTURE2D(_DownTex, sampler_SkyLinearClamp, uv));
                }
                return color / (weight.x + weight.y + weight.z);
            }
            ENDHLSL
        }
    }
}
