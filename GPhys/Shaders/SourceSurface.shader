Shader "GPhys/SourceSurface"
{
    Properties
    {
        _BaseMap("Base texture", 2D) = "white" {}
        _LayerMap("Second terrain layer", 2D) = "white" {}
        _BlendMask("Terrain blend modulation", 2D) = "white" {}
        _DetailMap("Terrain detail", 2D) = "gray" {}
        _NormalMap("Source normal", 2D) = "bump" {}
        _LayerNormal("Second terrain normal", 2D) = "bump" {}
        _BspLightMap("Baked lightmap", 2D) = "white" {}
        _BumpLight1("Directional lightmap 1", 2D) = "white" {}
        _BumpLight2("Directional lightmap 2", 2D) = "white" {}
        _BumpLight3("Directional lightmap 3", 2D) = "white" {}
        _Environment("Baked Source cubemap", Cube) = "" {}
        _EnvironmentMask("Reflection mask", 2D) = "white" {}
        _Cutoff("Alpha cutoff", Float) = -1
        _Opacity("Opacity", Float) = 1
        [HideInInspector] _SrcBlend("Source blend", Float) = 1
        [HideInInspector] _DstBlend("Destination blend", Float) = 0
        [HideInInspector] _ZWrite("Depth write", Float) = 1
        [HideInInspector] _Cull("Cull", Float) = 2
        [HideInInspector] _SourceZTest("Depth test", Float) = 4
        [HideInInspector] _SourceMode("Special Source shader", Float) = 0
        [HideInInspector] _SourceSolidAlpha("Base alpha is not opacity", Float) = 0
        [HideInInspector] _SourceGammaTint("Entity tint is in gamma space", Float) = 0
        [HideInInspector] _SourceColor("Material color", Vector) = (1,1,1,1)
        [HideInInspector] _SourceProxyId("Which material proxies drive this", Float) = 0
        [HideInInspector] _SourceProxyAlpha("Opacity from material proxies", Float) = 1
        [HideInInspector] _SourceScreen("Monitor contrast, saturation and refraction", Vector) = (0,1,0,0)
        [HideInInspector] _SourceSkyDepthBias("3D sky depth bias", Float) = 0
        [HideInInspector] _SourceUnlit("Unlit", Float) = 0
        [HideInInspector] _SourceNoFog("No fog", Float) = 0
        [HideInInspector] _SourceTint("Entity render tint", Vector) = (1,1,1,1)
        [HideInInspector] _SourceProbeWeight("Lit by the ambient cube", Float) = 0
        [HideInInspector] _SourceTwoTextures("Unlit second texture", Float) = 0
        [HideInInspector] _SourcePremultiplyOpacity("Multiply additive color by entity opacity", Float) = 0
        [HideInInspector] _SourceTextureScroll("Texture scroll speeds", Vector) = (0,0,0,0)
        [HideInInspector] _NormalFlags("Normal options", Vector) = (0,0,0,0)
        [HideInInspector] _SourceFog("Fog range", Vector) = (0,1,0,0)
        [HideInInspector] _FogPrimary("Primary fog", Vector) = (0,0,0,0)
        [HideInInspector] _FogSecondary("Secondary fog", Vector) = (0,0,0,0)
        [HideInInspector] _FogDirection("Fog direction", Vector) = (0,0,0,0)
        [HideInInspector] _Terrain("Terrain options", Vector) = (0,0,1,0)
        [HideInInspector] _LayerTransformU("Second terrain U transform", Vector) = (1,0,0,0)
        [HideInInspector] _LayerTransformV("Second terrain V transform", Vector) = (0,1,0,0)
        [HideInInspector] _EnvTint("Environment tint", Vector) = (1,1,1,1)
        [HideInInspector] _EnvResponse("Environment contrast, saturation and Fresnel", Vector) = (0,1,1,0)
        [HideInInspector] _EnvMip("Environment mip", Float) = 0
        [HideInInspector] _BaseAlphaMask("Base alpha reflection mask", Float) = 0
        [HideInInspector] _SelfIllum("Self illumination", Float) = 0
        [HideInInspector] _ReflectTint("Water reflection tint", Vector) = (1,1,1,0)
        [HideInInspector] _RefractTint("Water refraction tint", Vector) = (1,1,1,0)
        [HideInInspector] _WaterFogColor("Water fog tint", Vector) = (0.08,0.17,0.18,0)
        [HideInInspector] _WaterParams("Water distortion and absorption", Vector) = (0.8,0.2,0,5)
        [HideInInspector] _WaterScroll("Water normal scroll", Vector) = (0.03,0.015,-0.016,0.024)
        [HideInInspector] _WaterOptions("Water options", Vector) = (0,1,1,0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        Cull [_Cull]

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST, _LayerMap_ST, _NormalMap_ST, _LayerNormal_ST;
            float4 _NormalFlags, _SourceFog, _FogPrimary, _FogSecondary, _FogDirection;
            float4 _EnvTint, _EnvResponse, _ReflectTint, _RefractTint, _WaterFogColor, _WaterParams, _WaterScroll;
            float4 _WaterOptions, _Terrain, _LayerTransformU, _LayerTransformV;
            float _Cutoff, _Opacity, _EnvMip, _BaseAlphaMask, _SelfIllum, _SourceSkyDepthBias;
            float4 _SourceTint, _SourceTextureScroll;
            float _SourceUnlit, _SourceNoFog, _SourceTwoTextures, _SourcePremultiplyOpacity;
            // has to live in here. as a loose global, walls kept whatever the last prop drawn had set and lost their lightmap.
            float _SourceProbeWeight;
            float4 _SourceColor, _SourceScreen;
            float _SourceMode, _SourceSolidAlpha, _SourceGammaTint;
            float _SourceProxyId, _SourceProxyAlpha;
        CBUFFER_END
        #define OPACITY (_Opacity * _SourceProxyAlpha)

        float4 BiasSkyDepth(float4 position)
        {
            position.z = lerp(position.z, UNITY_RAW_FAR_CLIP_VALUE * position.w, _SourceSkyDepthBias);
            return position;
        }
        ENDHLSL

        Pass
        {
            Tags { "LightMode" = "UniversalForwardOnly" }
            ZWrite [_ZWrite]
            ZTest [_SourceZTest]
            Blend [_SrcBlend] [_DstBlend]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_local_fragment _ _SOURCE_TERRAIN
            #pragma multi_compile_local_fragment _ _SOURCE_BUMP
            #pragma multi_compile_local_fragment _ _SOURCE_REFLECTION
            #pragma multi_compile_local_fragment _ _SOURCE_WATER
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_LayerMap); SAMPLER(sampler_LayerMap);
            TEXTURE2D(_BlendMask); SAMPLER(sampler_BlendMask);
            TEXTURE2D(_DetailMap); SAMPLER(sampler_DetailMap);
            TEXTURE2D(_NormalMap); SAMPLER(sampler_NormalMap);
            TEXTURE2D(_LayerNormal); SAMPLER(sampler_LayerNormal);
            TEXTURE2D(_BspLightMap); SAMPLER(sampler_BakedLinearClamp);
            TEXTURE2D(_BumpLight1);
            TEXTURE2D(_BumpLight2);
            TEXTURE2D(_BumpLight3);
            TEXTURECUBE(_Environment); SAMPLER(sampler_Environment);
            TEXTURE2D(_EnvironmentMask); SAMPLER(sampler_EnvironmentMask);
            float4 _SourceUnderwaterFog, _SourceUnderwaterRange;
            TEXTURE2D(_SourceReflectionLeft); TEXTURE2D(_SourceReflectionRight);
            float4 _SourceReflectionState, _SourceReflectionLeftEye, _SourceReflectionRightEye;
            float4x4 _SourceReflectionLeftView, _SourceReflectionRightView;
            float _SourceDynamicCount;
            float4 _SourceLightPositions[16], _SourceLightColors[16], _SourceLightCones[16];
            float4 _SourceAmbientCube[6];
            float4 _SourceModelLightPositions[4], _SourceModelLightColors[4], _SourceModelLightDirections[4], _SourceModelLightFalloffs[4];

            struct Attributes
            {
                float3 position : POSITION;
                float3 normal : NORMAL;
                float4 tangent : TANGENT;
                float2 uv : TEXCOORD0;
                float2 luxel : TEXCOORD1;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float4 tangent : TEXCOORD2;
                float4 uv : TEXCOORD3;
                half layer : TEXCOORD4;
                float3 baked : TEXCOORD5;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.world = TransformObjectToWorld(input.position);
                output.position = BiasSkyDepth(TransformWorldToHClip(output.world));
                output.normal = TransformObjectToWorldNormal(input.normal);
                output.tangent = float4(TransformObjectToWorldDir(input.tangent.xyz), input.tangent.w * GetOddNegativeScale());
                output.uv = float4(input.uv, input.luxel);
                output.layer = input.color.a;
                // vrad's vertex light, gamma space and halved so it fits in a byte.
                output.baked = _SourceProbeWeight > 1.5 ? pow(max(input.color.rgb * 2.0, 0), 2.2) : 0;
                return output;
            }

            #define MODE_MODULATE2X 1
            #define MODE_MODULATE 2
            #define MODE_CLOUDS 3
            #define MODE_REFRACT 4
            #define MODE_WINDOW 5
            #define MODE_MONITOR 6
            #define MODE_CORE 7

            // rgb is what the fog looks like, a is how much of it there is.
            float4 FogOver(Varyings input)
            {
                if (_SourceSkyDepthBias > 0) return 0;
                float eyeDepth = -TransformWorldToView(input.world).z;
                if (_SourceUnderwaterFog.a > 0)
                {
                    float absorb = saturate((eyeDepth - _SourceUnderwaterRange.x) /
                        max(_SourceUnderwaterRange.y - _SourceUnderwaterRange.x, .02));
                    return float4(_SourceUnderwaterFog.rgb, absorb);
                }
                if (_FogDirection.w > .5) eyeDepth = distance(GetCameraPositionWS(), input.world);
                float factor = min(saturate((eyeDepth - _SourceFog.x) / max(_SourceFog.y - _SourceFog.x, .001)), _SourceFog.z);
                float align = .5 + .5 * dot(-UNITY_MATRIX_V[2].xyz, _FogDirection.xyz);
                float3 fog = lerp(_FogPrimary.rgb, lerp(_FogSecondary.rgb, _FogPrimary.rgb, align), _SourceFog.w);
                return float4(fog, factor * factor);
            }

            float3 Fog(float3 color, Varyings input)
            {
                if (_SourceNoFog > .5 && _SourceNoFog < 1.5) return color;
                float4 fog = FogOver(input);
                // anything that adds light fades to nothing instead of to fog.
                return lerp(color, _SourceNoFog > 1.5 ? 0 : fog.rgb, fog.a);
            }

            float4 CloudLayer(TEXTURE2D_PARAM(map, samp), float2 uv, float2 view, float speed, float height)
            {
                float turn = _Time.y * .065 * speed, c = cos(turn), s = sin(turn);
                float2x2 spin = float2x2(c, -s, s, c);
                return SAMPLE_TEXTURE2D_LOD(map, samp, saturate(mul(spin, uv - .5) + .5 + mul(spin, view) * .005 * height), 0);
            }

            static const float3 Basis1 = float3( .8164966,  0.0000000, .5773503);
            static const float3 Basis2 = float3(-.4082483,  .7071068, .5773503);
            static const float3 Basis3 = float3(-.4082483, -.7071068, .5773503);

            // DoLighting in common_vs_fxc.h, the four map lights that matter most to this model.
            float3 ModelLight(float3 positionWS, float3 normal)
            {
                float3 result = 0;
                for (int i = 0; i < 4; i++)
                {
                    float4 source = _SourceModelLightPositions[i], falloff = _SourceModelLightFalloffs[i], facing = _SourceModelLightDirections[i];
                    float3 delta = source.xyz - positionWS * source.w;
                    float reach = max(length(delta), .0001);
                    float3 direction = delta / reach;
                    float cone = falloff.w > 0 ? pow(saturate((dot(-direction, facing.xyz) - facing.w) * falloff.w), _SourceModelLightColors[i].w) : 1;
                    float fade = source.w > .5 ? 1.0 / max(falloff.x + falloff.y * reach + falloff.z * reach * reach, .0001) : 1;
                    result += _SourceModelLightColors[i].rgb * (saturate(dot(normal, direction)) * cone * fade);
                }
                return result;
            }

            float3 DynamicLight(float3 positionWS, float3 normal)
            {
                float3 result = 0;
                [loop]
                for (int i = 0; i < (int)min(_SourceDynamicCount, 16.0); i++)
                {
                    float3 delta = _SourceLightPositions[i].xyz - positionWS;
                    float distanceSquared = max(dot(delta, delta), .0001);
                    float falloff = saturate(1.0 - distanceSquared * _SourceLightPositions[i].w);
                    if (falloff <= 0) continue;
                    float3 direction = delta * rsqrt(distanceSquared);
                    float outer = _SourceLightCones[i].w;
                    float cone = outer < 0 ? 1.0 : smoothstep(outer, _SourceLightColors[i].w,
                        dot(-direction, _SourceLightCones[i].xyz));
                    result += _SourceLightColors[i].rgb * (cone * saturate(dot(normal, direction)) * falloff * falloff /
                        (1.0 + distanceSquared));
                }
                return result;
            }

            float3 Shine(float4 bend, float3 normal, float3 tangent, float3 bitangent, float3 eye)
            {
                float3 n = bend.xyz * 2 - 1;
                float3 bounced = reflect(-eye, normalize(tangent * n.x + bitangent * n.y + normal * n.z));
                float3 specular = SAMPLE_TEXTURECUBE_LOD(_Environment, sampler_Environment, bounced.xzy, _EnvMip).rgb * bend.a * _EnvTint.rgb;
                specular = lerp(specular, specular * specular, saturate(_EnvResponse.x));
                return lerp(dot(specular, float3(.299, .587, .114)), specular, _EnvResponse.y);
            }

            float4 Frag(Varyings input, FRONT_FACE_TYPE front : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.uv.xy;
                float2 luxel = input.uv.zw;
                float layer = input.layer;
                #if defined(_SOURCE_TERRAIN)
                    if (_Terrain.x > .5 && layer > 0.0 && layer < 1.0)
                    {
                        float2 mask = SAMPLE_TEXTURE2D(_BlendMask, sampler_BlendMask, uv).rg;
                        float start = saturate(mask.g - mask.r);
                        layer = smoothstep(start, max(start + .0001, saturate(mask.g + mask.r)), layer);
                    }
                #endif
                float3 n = float3(0, 0, 1);
                float3 normalWeights = 0;
                float4 flat = _NormalFlags.z > .5 ? float4(1.0 / 3.0, 1.0 / 3.0, 1.0 / 3.0, 1) : float4(.5, .5, 1, 1);
                float4 raw = flat;
                #if defined(_SOURCE_BUMP) || defined(_SOURCE_REFLECTION) || defined(_SOURCE_WATER)
                    float2 normalUv = TRANSFORM_TEX(uv, _NormalMap);
                    #if defined(_SOURCE_WATER)
                        normalUv += _Time.y * _WaterScroll.xy;
                    #endif
                    if (_NormalFlags.x > .5)
                        raw = SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, normalUv);
                    #if defined(_SOURCE_TERRAIN)
                        float4 layerNormal = _NormalFlags.y > .5 ?
                            SAMPLE_TEXTURE2D(_LayerNormal, sampler_LayerNormal, TRANSFORM_TEX(uv, _LayerNormal)) : flat;
                        raw = lerp(raw, layerNormal, layer);
                    #endif
                    #if defined(_SOURCE_WATER)
                        if (_NormalFlags.x > .5)
                            raw = .5 * (raw + SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap,
                                TRANSFORM_TEX(uv, _NormalMap) * 1.57 + _Time.y * _WaterScroll.zw));
                    #endif
                    if (_NormalFlags.z > .5)
                    {
                        normalWeights = raw.rgb;
                        n = normalize(raw.r * Basis1 + raw.g * Basis2 + raw.b * Basis3 + float3(0, 0, .0001));
                    }
                    else
                    {
                        n = normalize(raw.rgb * 2.0 - 1.0 + float3(0, 0, .0001));
                        normalWeights = saturate(float3(dot(n, Basis1), dot(n, Basis2), dot(n, Basis3)));
                        normalWeights *= normalWeights;
                        normalWeights /= max(dot(normalWeights, float3(1, 1, 1)), .0001);
                    }
                #endif

                float3 worldNormal = normalize(input.normal);
                #if defined(_SOURCE_REFLECTION) || defined(_SOURCE_WATER) || defined(_SOURCE_BUMP)
                    float3 tangent = normalize(input.tangent.xyz + float3(.00001, 0, 0));
                    float3 bitangent = cross(worldNormal, tangent) * input.tangent.w;
                    worldNormal = normalize(tangent * n.x + bitangent * n.y + worldNormal * n.z);
                #endif
                worldNormal *= IS_FRONT_VFACE(front, 1, -1);
                #if defined(_SOURCE_REFLECTION) || defined(_SOURCE_WATER)
                    float3 eye = GetWorldSpaceNormalizeViewDir(input.world);
                #endif

                #if defined(_SOURCE_WATER)
                    clip(.5 - _SourceReflectionState.w);
                    float3 reflectedDirection = reflect(-eye, normalize(lerp(normalize(input.normal), worldNormal, _WaterParams.x)));
                    float3 reflected = _WaterFogColor.rgb;
                    #if defined(_SOURCE_REFLECTION)
                        reflected = SAMPLE_TEXTURECUBE(_Environment, sampler_Environment, reflectedDirection.xzy).rgb;
                    #endif
                    float2 screen = GetNormalizedScreenSpaceUV(input.position);
                    float2 ripple = TransformWorldToViewDir(worldNormal - normalize(input.normal), false).xy;
                    if (_SourceReflectionState.y > .5 && _WaterOptions.y > .5 && _WaterOptions.w < .5 &&
                        abs(input.world.y - _SourceReflectionState.x) < .12)
                    {
                        bool right = false;
                        #if defined(USING_STEREO_MATRICES)
                            right = unity_StereoEyeIndex == 1;
                        #else
                            float3 toLeft = GetCameraPositionWS() - _SourceReflectionLeftEye.xyz;
                            float3 toRight = GetCameraPositionWS() - _SourceReflectionRightEye.xyz;
                            right = _SourceReflectionState.z > .5 && dot(toRight, toRight) < dot(toLeft, toLeft);
                        #endif
                        float4 position = right ? mul(_SourceReflectionRightView, float4(input.world, 1)) :
                            mul(_SourceReflectionLeftView, float4(input.world, 1));
                        float2 mirrorUv = position.xy / max(position.w, .001) * .5 + .5;
                        #if UNITY_UV_STARTS_AT_TOP
                            mirrorUv.y = 1.0 - mirrorUv.y;
                        #endif
                        mirrorUv += ripple * _WaterParams.x * .10;
                        float2 edge = 1.0 - abs(2.0 * mirrorUv - 1.0);
                        float border = saturate(22.0 * min(edge.x, edge.y));
                        float3 live = right ? SAMPLE_TEXTURE2D(_SourceReflectionRight, sampler_BakedLinearClamp, mirrorUv).rgb :
                            SAMPLE_TEXTURE2D(_SourceReflectionLeft, sampler_BakedLinearClamp, mirrorUv).rgb;
                        reflected = lerp(reflected, live, border);
                    }
                    float2 refractedUv = clamp(screen + ripple * _WaterParams.y * .14, .001, .999);
                    float surfaceDepth = -TransformWorldToView(input.world).z;
                    float back = LinearEyeDepth(SampleSceneDepth(refractedUv), _ZBufferParams);
                    if (back <= surfaceDepth + .015)
                    {
                        refractedUv = screen;
                        back = LinearEyeDepth(SampleSceneDepth(screen), _ZBufferParams);
                    }
                    float depth = max(back - surfaceDepth, 0.0);
                    float absorption = saturate((depth - _WaterParams.z) / max(_WaterParams.w - _WaterParams.z, .02)) *
                        _WaterOptions.y * _WaterOptions.z;
                    float facing = saturate(dot(eye, worldNormal));
                    float fresnel = _WaterOptions.x > .5 ? 1.0 : .02 + .98 * pow(1.0 - facing, 5.0);
                    if (_WaterOptions.y < .5) fresnel = max(fresnel, 1.0 - smoothstep(.65, .69, facing));
                    float3 transmitted = lerp(SampleSceneColor(refractedUv) * _RefractTint.rgb, _WaterFogColor.rgb, absorption);
                    return float4(Fog(lerp(transmitted, reflected * _ReflectTint.rgb, fresnel), input), 1);
                #else
                    if (_SourceMode == MODE_CLOUDS)
                    {
                        float3 surface = normalize(input.normal);
                        float3 along = normalize(input.tangent.xyz + float3(.00001, 0, 0));
                        float3 ray = -GetWorldSpaceNormalizeViewDir(input.world);
                        float2 slope = float2(dot(ray, along), dot(ray, cross(surface, along) * input.tangent.w));
                        float4 cloud = float4(0, 0, 0, 1);
                        [loop]
                        for (int step = 9; step >= 0; step--)
                        {
                            float4 inner = CloudLayer(TEXTURE2D_ARGS(_BaseMap, sampler_BaseMap), uv, slope, 4, step);
                            float4 middle = CloudLayer(TEXTURE2D_ARGS(_LayerMap, sampler_LayerMap), uv, slope, 2, step);
                            float4 outer = CloudLayer(TEXTURE2D_ARGS(_BlendMask, sampler_BlendMask), uv, slope, 1, step);
                            float cover = 1 - (1 - outer.a) * (1 - middle.a) * (1 - inner.a);
                            cover = saturate(pow(max(cover, .00001), lerp(5, .8625, step / 9.0)));
                            cloud.rgb = inner.rgb * inner.a + middle.rgb * middle.a + outer.rgb * outer.a + cloud.rgb * (1 - cover);
                            cloud.a *= 1 - cover;
                        }
                        return float4(cloud.rgb, (1 - cloud.a) * OPACITY);
                    }
                    if (_SourceMode == MODE_REFRACT)
                    {
                        float4 bend = _NormalFlags.x > .5 ? SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, TRANSFORM_TEX(uv, _NormalMap) + _SourceTextureScroll.xy * _Time.y) : float4(.5, .5, 1, 0);
                        float2 behind = GetNormalizedScreenSpaceUV(input.position) + (bend.xy * 2 - 1) * bend.a * _SourceScreen.z * OPACITY;
                        float3 seen = SampleSceneColor(clamp(behind, .001, .999)) * _RefractTint.rgb;
                        // $masked. valve keeps depth in the frame's alpha, so only things right up close get torn and the background stays put.
                        float torn = 1;
                        if (_RefractTint.w > 0)
                            torn = 1 - saturate(LinearEyeDepth(SampleSceneDepth(clamp(behind, .001, .999)), _ZBufferParams) * _RefractTint.w);
                        if (_SourceScreen.w > .5)
                            seen *= 2 * SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, TRANSFORM_TEX(uv, _NormalMap) + _SourceTextureScroll.xy * _Time.y).rgb;
                        #if defined(_SOURCE_REFLECTION)
                            seen += Shine(bend, normalize(input.normal), tangent, bitangent, eye);
                        #endif
                        return float4(Fog(seen, input), torn);
                    }
                    if (_SourceMode == MODE_CORE)
                    {
                        // core_ps2x.fxc. valve wrote the ball's middle into the shader by hand, we can just ask where it is.
                        float3 middle = UNITY_MATRIX_M._m03_m13_m23, out3 = input.world - middle;
                        float radius = 1.05 * length(out3), along = dot(GetCameraPositionWS() - middle, normalize(input.world - GetCameraPositionWS()));
                        float3 fromEye = GetCameraPositionWS() - middle;
                        float disc = along * along - dot(fromEye, fromEye) + radius * radius;
                        float through = 2 * sqrt(max(disc, 0)) / (430 * .019);
                        float3 facing = normalize(out3).xzy, share = abs(facing), at = .5 * (facing + 1);
                        float2 flow = share.z * SAMPLE_TEXTURE2D_LOD(_LayerMap, sampler_LayerMap, at.xy, 0).xy
                            + share.y * SAMPLE_TEXTURE2D_LOD(_LayerMap, sampler_LayerMap, at.xz, 0).xy
                            + share.x * SAMPLE_TEXTURE2D_LOD(_LayerMap, sampler_LayerMap, at.yz, 0).xy + _Time.y * _WaterScroll.xy;
                        float4 bend = SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, flow);
                        float2 push = (bend.xy * 2 - 1) * bend.a * _SourceScreen.z * through;
                        float3 seen = SampleSceneColor(clamp(GetNormalizedScreenSpaceUV(input.position) + push, .001, .999)) * _RefractTint.rgb;
                        #if defined(_SOURCE_REFLECTION)
                            seen += Shine(bend, normalize(input.normal), tangent, bitangent, eye);
                        #endif
                        float4 glow = SAMPLE_TEXTURE2D_LOD(_BlendMask, sampler_BlendMask, push + float2(through, _SourceScreen.x), 0);
                        return float4(Fog(lerp(seen, glow.rgb, glow.a), input), step(0, disc) * OPACITY);
                    }
                    float4 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, TRANSFORM_TEX(uv, _BaseMap) + _SourceTextureScroll.xy * _Time.y);
                    // these multiply what is already there, in gamma space, so grey (or white) has to mean "leave it alone".
                    if (_SourceMode == MODE_MODULATE2X)
                    {
                        float3 stain = lerp(.5, LinearToSRGB(base.rgb), OPACITY * lerp(base.a, 1, _SourceSolidAlpha));
                        return float4(.5 * pow(max(2 * lerp(stain, .5, FogOver(input).a), 0), 2.2), 1);
                    }
                    if (_SourceMode == MODE_MODULATE)
                        return float4(lerp(lerp(1, base.rgb, base.a * OPACITY), 1, FogOver(input).a), 1);
                    if (_SourceTwoTextures > .5)
                    {
                        base.rgb *= SAMPLE_TEXTURE2D(_LayerMap, sampler_LayerMap, TRANSFORM_TEX(uv, _LayerMap) + _SourceTextureScroll.zw * _Time.y).rgb;
                        base.a = 1;
                    }
                    #if defined(_SOURCE_TERRAIN)
                        float2 layerUv = float2(dot(_LayerTransformU.xyz, float3(uv, 1)), dot(_LayerTransformV.xyz, float3(uv, 1)));
                        base = lerp(base, SAMPLE_TEXTURE2D(_LayerMap, sampler_LayerMap, layerUv), layer);
                    #endif
                    if (_Terrain.y > 0)
                    {
                        float3 detail = SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, uv * _Terrain.z).rgb;
                        base.rgb *= lerp(1.0, detail * 2.0, _Terrain.y);
                    }
                    clip(base.a - _Cutoff);
                    float3 light = SAMPLE_TEXTURE2D(_BspLightMap, sampler_BakedLinearClamp, luxel).rgb;
                    #if defined(_SOURCE_BUMP)
                        light = normalWeights.x * SAMPLE_TEXTURE2D(_BumpLight1, sampler_BakedLinearClamp, luxel).rgb
                            + normalWeights.y * SAMPLE_TEXTURE2D(_BumpLight2, sampler_BakedLinearClamp, luxel).rgb
                            + normalWeights.z * SAMPLE_TEXTURE2D(_BumpLight3, sampler_BakedLinearClamp, luxel).rgb;
                    #endif
                    if (_SourceProbeWeight > .5)
                    {
                        float3 weight = worldNormal * worldNormal;
                        light = weight.x * _SourceAmbientCube[worldNormal.x >= 0 ? 0 : 1].rgb
                            + weight.z * _SourceAmbientCube[worldNormal.z >= 0 ? 2 : 3].rgb
                            + weight.y * _SourceAmbientCube[worldNormal.y >= 0 ? 4 : 5].rgb
                            + input.baked + ModelLight(input.world, worldNormal);
                    }
                    float3 tint = _SourceColor.rgb * (_SourceGammaTint > .5 ? pow(max(_SourceTint.rgb, 0), 2.2) : _SourceTint.rgb);
                    float3 illumination = _SourceUnlit > .5 ? float3(1, 1, 1) :
                        lerp(light + DynamicLight(input.world, worldNormal), 1.0, _SelfIllum * base.a);
                    #if defined(_SOURCE_REFLECTION)
                        if (_SourceMode == MODE_WINDOW)
                            return float4(Fog(SAMPLE_TEXTURECUBE_LOD(_Environment, sampler_Environment, -eye.xzy, 0).rgb * tint, input), OPACITY);
                    #endif
                    float3 color = base.rgb * tint * illumination;
                    if (_SourceMode == MODE_MONITOR)
                    {
                        color = lerp(color, color * color, _SourceScreen.x);
                        color = lerp(dot(color, 1.0 / 3.0), color, _SourceScreen.y);
                    }
                    #if defined(_SOURCE_REFLECTION)
                        float3 reflectedDirection = reflect(-eye, worldNormal);
                        float3 reflected = SAMPLE_TEXTURECUBE_LOD(_Environment, sampler_Environment, reflectedDirection.xzy, _EnvMip).rgb;
                        float3 mask = SAMPLE_TEXTURE2D(_EnvironmentMask, sampler_EnvironmentMask, uv).rgb;
                        mask *= lerp(1.0, raw.a, _NormalFlags.w) * lerp(1.0, 1.0 - base.a, _BaseAlphaMask);
                        float3 specular = reflected * _EnvTint.rgb * mask;
                        specular = lerp(specular, specular * specular, saturate(_EnvResponse.x));
                        specular = lerp(dot(specular, float3(.299, .587, .114)), specular, _EnvResponse.y);
                        float fresnel = pow(1.0 - saturate(dot(worldNormal, eye)), 5.0);
                        color += specular * lerp(fresnel, 1.0, saturate(_EnvResponse.z));
                    #endif
                    return float4(Fog(color * lerp(1.0, OPACITY, _SourcePremultiplyOpacity), input), lerp(base.a, 1, _SourceSolidAlpha) * OPACITY);
                #endif
            }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma multi_compile_instancing
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            struct DepthInput
            {
                float3 position : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct DepthVaryings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            DepthVaryings DepthVert(DepthInput input)
            {
                DepthVaryings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.position = BiasSkyDepth(TransformObjectToHClip(input.position));
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }
            float4 DepthFrag(DepthVaryings input) : SV_Target
            {
                if (_Cutoff >= 0) clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a - _Cutoff);
                return 0;
            }
            ENDHLSL
        }
    }
}
