// script_intro's picture. two shots go in, one weird dream comes out.
// the blends are IntroScreenSpaceEffect_ps2x.fxc from source sdk 2013, one case per $mode.
Shader "Hidden/GPhys/SourceIntro"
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

            TEXTURE2D(_IntroScene);
            TEXTURE2D(_IntroPlayer);
            float4x4 _IntroTurn[2];
            float4 _IntroEye[2];
            float4 _IntroFade;
            float4 _IntroModes;  // mode, next mode, how far along, 1 when the player's shot is live
            float4 _IntroScreen; // half size of the picture at one meter, exposure

            float3 ToHsv(float3 rgb)
            {
                float low = min(min(rgb.r, rgb.g), rgb.b), high = max(max(rgb.r, rgb.g), rgb.b), delta = high - low;
                if (delta <= 0) return float3(-1, 0, high);
                float hue = rgb.r == high ? (rgb.g - rgb.b) / delta : rgb.g == high ? 2 + (rgb.b - rgb.r) / delta : 4 + (rgb.r - rgb.g) / delta;
                hue *= 60;
                return float3(hue < 0 ? hue + 360 : hue, delta / high, high);
            }

            float3 ToRgb(float3 hsv)
            {
                if (hsv.y == 0) return hsv.zzz;
                float h = hsv.x / 60, f = h - floor(h), v = hsv.z;
                float p = v * (1 - hsv.y), q = v * (1 - hsv.y * f), t = v * (1 - hsv.y * (1 - f));
                if (h < 1) return float3(v, t, p);
                if (h < 2) return float3(q, v, p);
                if (h < 3) return float3(p, v, t);
                if (h < 4) return float3(p, q, v);
                if (h < 5) return float3(t, p, v);
                return float3(v, p, q);
            }

            float Hump(float light)
            {
                return saturate(light < .4 ? light / .4 : light > .7 ? 1 - (light - .7) / .3 : 1);
            }

            float3 Mix(int mode, float3 scene, float3 gman)
            {
                float sceneLight = dot(scene, 1.0 / 3.0), gmanLight = dot(gman, 1.0 / 3.0);
                if (mode == 0) return (1 - sceneLight) * gman;
                if (mode == 1) return gmanLight < .3 ? 1 - gman : (1 - gman) * sceneLight;
                if (mode == 2) return min(gmanLight.xxx, scene);
                if (mode == 3) return lerp(gmanLight.xxx, scene, Hump(gmanLight));
                if (mode == 4) return lerp(gman, scene, Hump(gmanLight));
                if (mode == 5)
                {
                    if (scene.r > 0) return scene;
                    float3 hsv = ToHsv(gman);
                    float push = hsv.z - .5;
                    hsv.z *= 1 + push;
                    hsv.y *= 1 - push;
                    return ToRgb(hsv);
                }
                if (mode == 6) return scene + gman;
                if (mode == 7) return scene;
                if (mode == 8) return gman;
                return saturate(scene * scene * 2) + gman * saturate(1 - sceneLight * 2);
            }

            // same shoulder as SourceHDR, because these shots never went through it.
            float3 Expose(float3 color)
            {
                color = max(color * _IntroScreen.z, 0);
                float peak = max(color.r, max(color.g, color.b));
                return color * (peak > .8 ? (.8 + .2 * (1 - exp(-(peak - .8) * 5))) / peak : 1);
            }

            float4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                #if defined(USING_STEREO_MATRICES)
                int eye = unity_StereoEyeIndex;
                #else
                int eye = 0;
                #endif
                float2 clip = input.texcoord * 2 - 1;
                float3 ray = mul((float3x3)_IntroTurn[eye], float3((clip + _IntroEye[eye].zw) * _IntroEye[eye].xy, -1));
                float2 at = ray.xy / max(ray.z, .0001) / _IntroScreen.xy;
                bool live = _IntroModes.w > .5;
                if (!live && (ray.z <= 0 || any(abs(at) > 1))) return float4(0, 0, 0, 1);
                at = at * .5 + .5;
                float3 scene = Expose(SAMPLE_TEXTURE2D_LOD(_IntroScene, sampler_LinearClamp, at, 0).rgb);
                float3 gman = live
                    ? SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, input.texcoord, 0).rgb
                    : Expose(SAMPLE_TEXTURE2D_LOD(_IntroPlayer, sampler_LinearClamp, at, 0).rgb);
                // two passes over black with ordinary alpha, dip in the middle and all.
                float along = _IntroModes.z;
                float3 color = max(Mix((int)_IntroModes.x, scene, gman), 0) * (1 - along);
                if (along > 0) color = lerp(color, max(Mix((int)_IntroModes.y, scene, gman), 0), along);
                return float4(lerp(color, _IntroFade.rgb, _IntroFade.a), 1);
            }
            ENDHLSL
        }
    }
}
