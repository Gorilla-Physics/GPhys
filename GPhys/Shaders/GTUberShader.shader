// Modified from Another Axiom Inc.'s GT_CustomMapExample GTUberShader at ddf565e5b5e6fdae90d21e071588ac9a95a6d7fc.
// https://github.com/Another-Axiom/GT_CustomMapExample/tree/ddf565e5b5e6fdae90d21e071588ac9a95a6d7fc/Assets/Shaders
// This shader is licensed under CC BY-NC-SA 4.0. See GTUberShader-LICENSE.txt.
// The GPhys changes inline the passes and add URP realtime lights and shadows.

Shader "GPhys/GTUberShader"
{


    HLSLINCLUDE
        #if __RESHARPER__
            #define LIGHTMAP_ON 1
            #define _USE_DAY_NIGHT_LIGHTMAP 1
            #define _USE_TEXTURE 1
            #define USE_TEXTURE__AS_MASK 0
            #define _UV_WAVE_WARP 0
            #define _USE_WEATHER_MAP 1
            #define _EMISSION 1
            #define _EMISSION_USE_UV_WAVE_WARP 1
            #define _GT_RIM_LIGHT 1
            #define _WATER_EFFECT 1
            #define _WATER_CAUSTICS 1
            #define _ZONE_LIQUID_SHAPE__CYLINDER 1
            #define _HEIGHT_BASED_WATER_EFFECT 1
            #define _GLOBAL_ZONE_LIQUID_TYPE__LAVA 1
            #define _USE_TEX_ARRAY_ATLAS 1
            #define _LIQUID_CONTAINER 1
            #define _USE_DEFORM_MAP 1
            #define _USE_DAY_NIGHT_LIGHTMAP 1
            #define DIRLIGHTMAP_COMBINED 1
            #define _UNITY_EDIT_MODE 0
        #endif

#ifndef GT_UBER_COMMON_INCLUDE
#define GT_UBER_COMMON_INCLUDE

#if __RESHARPER__
#define _USE_TEX_ARRAY_ATLAS 1
#endif


#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/GlobalSamplers.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Texture.hlsl"

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

#define THREE_HALFS_PI 4.71238898038469

#define _DECLARE_TEX2D(texture_name) TEXTURE2D(texture_name); SAMPLER(sampler##texture_name);
#define _SAMPLE_TEX2D(texture_name, uv) SAMPLE_TEXTURE2D(texture_name, sampler##texture_name, uv);

SAMPLER(sampler_linear_repeat);

#if _USE_TEX_ARRAY_ATLAS

    #define DECLARE_ATLASABLE_TEX2D(texName) \
        TEXTURE2D_ARRAY(texName##_Atlas)

    #define DECLARE_ATLASABLE_SAMPLER(samplerName) \
        SAMPLER(samplerName##_Atlas)

    #define SAMPLE_ATLASABLE_TEX2D(texName, samplerName, coord2, mipBias) \
        SAMPLE_TEXTURE2D_ARRAY_BIAS(texName##_Atlas, samplerName##_Atlas, coord2, texName##_AtlasSlice, mipBias)

    #define SAMPLE_ATLASABLE_TEX2D_LOD(texName, samplerName, coord2, mipLODLevel) \
        SAMPLE_TEXTURE2D_ARRAY_LOD(texName##_Atlas, samplerName, coord2, texName##_AtlasSlice, mipLODLevel)

#else

    #define DECLARE_ATLASABLE_TEX2D(texName) \
        TEXTURE2D(texName)

    #define DECLARE_ATLASABLE_SAMPLER(samplerName) \
        SAMPLER(samplerName)

    #define SAMPLE_ATLASABLE_TEX2D(texName, samplerName, coord2, mipBias) \
        SAMPLE_TEXTURE2D_BIAS(texName, samplerName, coord2, mipBias)

    #define SAMPLE_ATLASABLE_TEX2D_LOD(texName, samplerName, coord2, mipLODLevel) \
        SAMPLE_TEXTURE2D_LOD(texName, samplerName, coord2, mipLODLevel)

#endif

#if _USE_TEX_ARRAY_ATLAS && _TEX_ARRAY_SLICE_SOURCE__TWO_IN_ALPHA

inline void Unpack2TexArraySlicesFromAlpha(float packedValue, out half alpha, out float slice1, out float slice2) {
    uint intVal = asuint(packedValue);
    const uint mask10Bits = 0x3FF;
    const uint mask11Bits = 0x7FF;

    alpha = (half)(intVal & mask10Bits) / 1023.0h;
    slice1 = (float)((intVal >> 10) & mask11Bits);
    slice2 = (float)((intVal >> 21) & mask11Bits);
}

#endif

#endif
#ifndef GT_UBER_FUNCS_INCLUDE
#define GT_UBER_FUNCS_INCLUDE

#ifndef GT_UBER_GLOBALS_INCLUDE
#define GT_UBER_GLOBALS_INCLUDE

_DECLARE_TEX2D(_GT_BlueNoiseTex)
float4 _GT_BlueNoiseTex_WH;

float  _GT_Time;
float  _GT_iFrame;
float3 _GT_WorldSpaceCameraPos;

#define MAX_PAWNS 10
float4x4 _GT_PawnData[MAX_PAWNS];
int _GT_PawnActiveCount;

int _GT_ShaderVolumesActive;
float4x4 _GT_ShaderVolumes[16];



#ifndef GT_UBER_GLOBALS_GAMEMODES_INCLUDE
#define GT_UBER_GLOBALS_GAMEMODES_INCLUDE



int _GTGameModes_PlayableBoundary_IsEnabled = 0;

half3 _GTGameModes_PlayableBoundary_Cylinders_Centers[8];
half2 _GTGameModes_PlayableBoundary_Cylinders_RadiusHeights[8];

float _GTGameModes_PlayableBoundary_NonZeroSmoothRadius = 16.0;



int _GreyZoneActive;


#endif




static const float3x3 _GT_CG_Protanomaly =
{
     0.458064,	 0.679578,	-0.137642,
     0.092785,	 0.846313,	0.060902,
    -0.007494,	-0.016807,	1.024301,
};

static const float3x3 _GT_CG_Protanopia =
{
     0.152286,  1.052583, -0.204868,
     0.114503,  0.786281,  0.099216,
    -0.003882, -0.048116,  1.051998
};

static const float3x3 _GT_CG_Deuteranomaly =
{
     0.547494, 0.607765, -0.155259,
     0.181692, 0.781742,  0.036566,
    -0.010410, 0.027275,  0.983136
};

static const float3x3 _GT_CG_Deuteranopia =
{
     0.367322, 0.860646, -0.227968,
     0.280085, 0.672501,  0.047413,
    -0.011820, 0.042940,  0.968881
};

static const float3x3 _GT_CG_Tritanomaly =
{
     1.193214,	-0.109812,	-0.083402,
    -0.058496,	 0.979410,	 0.079086,
    -0.002346,	 0.403492,	 0.598854
};

static const float3x3 _GT_CG_Tritanopia =
{
    1.255528, -0.076749, -0.178779,
   -0.078411,  0.930809,  0.147602,
    0.004733,  0.691367,  0.303900
};

static const float3x3 _GT_CG_Achromatomaly =
{
    0.618, 0.320, 0.062,
    0.163, 0.775, 0.062,
    0.163, 0.320, 0.516
};

static const float3x3 _GT_CG_Achromatopsia =
{
    0.2126, 0.7152, 0.0722,
    0.2126, 0.7152, 0.0722,
    0.2126, 0.7152, 0.0722
};

#endif

#ifndef GT_UBER_BLEND_FUNCS_INCLUDE
#define GT_UBER_BLEND_FUNCS_INCLUDE

#define DECLARE_Blend_ColorBurn(var_t, _nt, lrp_t) \
var_t Blend_ColorBurn (var_t a, var_t b) { return _nt(1.0) - (_nt(1.0) - b)/a; } \
var_t Blend_ColorBurn (var_t a, var_t b, lrp_t blend) { return lerp(a, Blend_ColorBurn(a, b), blend); }

#define DECLARE_Blend_Darken(var_t, _nt, lrp_t) \
var_t Blend_Darken (var_t a, var_t b) { return min(b, a); } \
var_t Blend_Darken (var_t a, var_t b, lrp_t blend) { return lerp(a, Blend_Darken(a, b), blend); }

#define DECLARE_Blend_Difference(var_t, _nt, lrp_t) \
var_t Blend_Difference (var_t a, var_t b) { return abs(b - a); } \
var_t Blend_Difference (var_t a, var_t b, lrp_t blend) { return lerp(a, Blend_Difference(a, b), blend); }

#define DECLARE_Blend_Dodge(var_t, _nt, lrp_t) \
var_t Blend_Dodge (var_t a, var_t b) { return a / (_nt(1.0) - b); } \
var_t Blend_Dodge (var_t a, var_t b, lrp_t blend) { return lerp(a, Blend_Dodge(a, b), blend); }

#define DECLARE_Blend_Divide(var_t, _nt, lrp_t) \
var_t Blend_Divide (var_t a, var_t b) { return a / (b + _nt(0.000000000001)); } \
var_t Blend_Divide (var_t a, var_t b, lrp_t blend) { return lerp(a, Blend_Dodge(a, b), blend); }

#define DECLARE_Blend_Exclusion(var_t, _nt, lrp_t) \
var_t Blend_Exclusion (var_t a, var_t b) { return b + a - (_nt(2.0) * b * a); } \
var_t Blend_Exclusion (var_t a, var_t b, lrp_t blend) { return lerp(a, Blend_Exclusion(a, b), blend); }

#define DECLARE_Blend_HardMix(var_t, _nt, lrp_t) \
var_t Blend_HardMix (var_t a, var_t b) { return step(_nt(1.0) - a, b); } \
var_t Blend_HardMix (var_t a, var_t b, lrp_t blend) { return lerp(a, Blend_HardMix(a, b), blend); }

#define DECLARE_Blend_Lighten(var_t, _nt, lrp_t) \
var_t Blend_Lighten (var_t a, var_t b) { return max(b, a); } \
var_t Blend_Lighten (var_t a, var_t b, lrp_t blend) { return lerp(a, Blend_Lighten(a, b), blend); }

#define DECLARE_Blend_LinearBurn(var_t, _nt, lrp_t) \
var_t Blend_LinearBurn (var_t a, var_t b) { return a + b - _nt(1.0); } \
var_t Blend_LinearBurn (var_t a, var_t b, lrp_t blend) { return lerp(a, Blend_LinearBurn(a, b), blend); }

#define DECLARE_Blend_LinearDodge(var_t, _nt, lrp_t) \
var_t Blend_LinearDodge (var_t a, var_t b) { return a + b; } \
var_t Blend_LinearDodge (var_t a, var_t b, lrp_t blend) { return lerp(a, Blend_LinearDodge(a, b), blend); }

#define DECLARE_Blend_LinearLight(var_t, _nt, lrp_t) \
var_t Blend_LinearLight (var_t a, var_t b) { return b < _nt(0.5) ? max(a + (_nt(2.0) * b) - _nt(1.0), _nt(0.0)) : min(a + _nt(2.0) * (b - _nt(0.5)), _nt(1.0)); } \
var_t Blend_LinearLight (var_t a, var_t b, lrp_t blend) { return lerp(a, Blend_LinearLight(a, b), blend); }

#define DECLARE_Blend_LinearLightAddSub(var_t, _nt, lrp_t) \
var_t Blend_LinearLightAddSub (var_t a, var_t b) { return b + _nt(2.0) * a - _nt(1.0); } \
var_t Blend_LinearLightAddSub (var_t a, var_t b, lrp_t blend) { return lerp(a, Blend_LinearLightAddSub(a, b), blend); }

#define DECLARE_Blend_Multiply(var_t, _nt, lrp_t) \
var_t Blend_Multiply (var_t a, var_t b) { return a * b; } \
var_t Blend_Multiply (var_t a, var_t b, lrp_t blend) { return lerp(a, Blend_Multiply(a, b), blend); }

#define DECLARE_Blend_Negation(var_t, _nt, lrp_t) \
var_t Blend_Negation (var_t a, var_t b) { return _nt(1.0) - abs(_nt(1.0) - b - a); } \
var_t Blend_Negation (var_t a, var_t b, lrp_t blend) { return lerp(a, Blend_Negation(a, b), blend); }

#define DECLARE_Blend_Subtract(var_t, _nt, lrp_t) \
var_t Blend_Subtract (var_t a, var_t b) { return a - b; } \
var_t Blend_Subtract (var_t a, var_t b, lrp_t blend) { return lerp(a, Blend_Subtract(a, b), blend); }

#define DECLARE_Blend_Screen(var_t, _nt, lrp_t) \
var_t Blend_Screen (var_t a, var_t b) { return _nt(1.0) - (_nt(1.0) - b) * (_nt(1.0) - a); } \
var_t Blend_Screen (var_t a, var_t b, lrp_t blend) { return lerp(a, Blend_Screen(a, b), blend); }

#define DECLARE_Blend_Overwrite(var_t, _nt, lrp_t) \
var_t Blend_Overwrite (var_t a, var_t b, lrp_t blend) { return lerp(a, b, blend); }

#define DECLARE_Blend_HardLight(var_t, _nt, lrp_t) \
var_t Blend_HardLight (var_t a, var_t b)                                   \
{                                                                          \
    var_t result1 = _nt(1.0) - _nt(2.0) * (_nt(1.0) - a) * (_nt(1.0) - b); \
    var_t result2 = _nt(2.0) * a * b;                                      \
    var_t zeroOrOne = step(b, _nt(0.5));                                   \
    return result2 * zeroOrOne + (_nt(1.0) - zeroOrOne) * result1;         \
}                                                                          \
var_t Blend_HardLight (var_t a, var_t b, lrp_t blend) { return lerp(a, Blend_HardLight(a, b), blend); }

#define DECLARE_Blend_Overlay(var_t, _nt, lrp_t) \
var_t Blend_Overlay (var_t a, var_t b)                                     \
{                                                                          \
    var_t result1 = _nt(1.0) - _nt(2.0) * (_nt(1.0) - a) * (_nt(1.0) - b); \
    var_t result2 = _nt(2.0) * a * b;                                      \
    var_t zeroOrOne = step(a, _nt(0.5));                                   \
    return result2 * zeroOrOne + (_nt(1.0) - zeroOrOne) * result1;         \
}                                                                          \
var_t Blend_Overlay (var_t a, var_t b, lrp_t blend) { return lerp(a, Blend_Overlay(a, b), blend); }

#define DECLARE_Blend_PinLight(var_t, _nt, lrp_t) \
var_t Blend_PinLight (var_t a, var_t b)                         \
{                                                               \
    var_t check = step (_nt(0.5), b);                           \
    var_t result1 = check * max(_nt(2.0) * (a - _nt(0.5)), b);  \
    return result1 + (_nt(1.0) - check) * min(_nt(2.0) * a, b); \
}                                                               \
var_t Blend_PinLight (var_t a, var_t b, lrp_t blend) { return lerp(a, Blend_PinLight(a, b), blend); }

#define DECLARE_Blend_SoftLight(var_t, _nt, lrp_t) \
var_t Blend_SoftLight (var_t a, var_t b)                                                 \
{                                                                                        \
    var_t result1 = _nt(2.0) * a * b + a * a * (_nt(1.0) - _nt(2.0) * b);                \
    var_t result2 = sqrt(a) * (_nt(2.0) * b - _nt(1.0)) + _nt(2.0) * a * (_nt(1.0) - b); \
    var_t zeroOrOne = step(_nt(0.5), b);                                                 \
    return result2 * zeroOrOne + (_nt(1.0) - zeroOrOne) * result1;                       \
}                                                                                        \
var_t Blend_SoftLight (var_t a, var_t b, lrp_t blend) { return lerp(a, Blend_SoftLight(a, b), blend); }

#define DECLARE_Blend_VividLight(var_t, _nt, lrp_t) \
var_t Blend_VividLight (var_t a, var_t b)                          \
{                                                                  \
    var_t result1 = _nt(1.0) - (_nt(1.0) - b) / (_nt(2.0) * a);    \
    var_t result2 = b / (_nt(2.0) * (_nt(1.0) - a));               \
    var_t zeroOrOne = step(_nt(0.5), a);                           \
    return result2 * zeroOrOne + (_nt(1.0) - zeroOrOne) * result1; \
}                                                                  \
var_t Blend_VividLight (var_t a, var_t b, lrp_t blend) { return lerp(a, Blend_VividLight(a, b), blend); }

#define DECLARE_BLEND_FUNCS_FOR(var_t, _nt, lrp_t) \
    DECLARE_Blend_ColorBurn         (var_t, _nt, lrp_t) \
    DECLARE_Blend_Darken            (var_t, _nt, lrp_t) \
    DECLARE_Blend_Difference        (var_t, _nt, lrp_t) \
    DECLARE_Blend_Dodge             (var_t, _nt, lrp_t) \
    DECLARE_Blend_Divide            (var_t, _nt, lrp_t) \
    DECLARE_Blend_Exclusion         (var_t, _nt, lrp_t) \
    DECLARE_Blend_HardMix           (var_t, _nt, lrp_t) \
    DECLARE_Blend_Lighten           (var_t, _nt, lrp_t) \
    DECLARE_Blend_LinearBurn        (var_t, _nt, lrp_t) \
    DECLARE_Blend_LinearDodge       (var_t, _nt, lrp_t) \
    DECLARE_Blend_LinearLight       (var_t, _nt, lrp_t) \
    DECLARE_Blend_LinearLightAddSub (var_t, _nt, lrp_t) \
    DECLARE_Blend_Multiply          (var_t, _nt, lrp_t) \
    DECLARE_Blend_Negation          (var_t, _nt, lrp_t) \
    DECLARE_Blend_Subtract          (var_t, _nt, lrp_t) \
    DECLARE_Blend_Screen            (var_t, _nt, lrp_t) \
    DECLARE_Blend_Overwrite         (var_t, _nt, lrp_t) \
    DECLARE_Blend_HardLight         (var_t, _nt, lrp_t) \
    DECLARE_Blend_Overlay           (var_t, _nt, lrp_t) \
    DECLARE_Blend_PinLight          (var_t, _nt, lrp_t) \
    DECLARE_Blend_SoftLight         (var_t, _nt, lrp_t) \
    DECLARE_Blend_VividLight        (var_t, _nt, lrp_t)

#define f(n) n##f
#define h(n) n##h

DECLARE_BLEND_FUNCS_FOR(float , f, float)
DECLARE_BLEND_FUNCS_FOR(float2, f, float)
DECLARE_BLEND_FUNCS_FOR(float3, f, float)
DECLARE_BLEND_FUNCS_FOR(float4, f, float)

DECLARE_BLEND_FUNCS_FOR(half , h, half)
DECLARE_BLEND_FUNCS_FOR(half2, h, half)
DECLARE_BLEND_FUNCS_FOR(half3, h, half)
DECLARE_BLEND_FUNCS_FOR(half4, h, half)

#undef f
#undef h
#undef DECLARE_BLEND_FUNCS_FOR

#undef DECLARE_Blend_ColorBurn
#undef DECLARE_Blend_Darken
#undef DECLARE_Blend_Difference
#undef DECLARE_Blend_Dodge
#undef DECLARE_Blend_Divide
#undef DECLARE_Blend_Exclusion
#undef DECLARE_Blend_HardMix
#undef DECLARE_Blend_Lighten
#undef DECLARE_Blend_LinearBurn
#undef DECLARE_Blend_LinearDodge
#undef DECLARE_Blend_LinearLight
#undef DECLARE_Blend_LinearLightAddSub
#undef DECLARE_Blend_Multiply
#undef DECLARE_Blend_Negation
#undef DECLARE_Blend_Subtract
#undef DECLARE_Blend_Screen
#undef DECLARE_Blend_Overwrite
#undef DECLARE_Blend_HardLight
#undef DECLARE_Blend_Overlay
#undef DECLARE_Blend_PinLight
#undef DECLARE_Blend_SoftLight
#undef DECLARE_Blend_VividLight

#endif
#ifndef MATH_UTILS_MAP_INCLUDE
#define MATH_UTILS_MAP_INCLUDE

#define DECLARE_MAP_FUNC(var_t) \
var_t map(var_t value, var_t src_min, var_t src_max, var_t dst_min, var_t dst_max)     \
    { return dst_min + (value - src_min) * (dst_max - dst_min) / (src_max - src_min); } \

DECLARE_MAP_FUNC(float)
DECLARE_MAP_FUNC(float2)
DECLARE_MAP_FUNC(float3)
DECLARE_MAP_FUNC(float4)

DECLARE_MAP_FUNC(half)
DECLARE_MAP_FUNC(half2)
DECLARE_MAP_FUNC(half3)
DECLARE_MAP_FUNC(half4)

#undef DECLARE_MAP_FUNC

#endif

uint seed(float3 p)
{
	return 19u * p.x + 47u * p.y + 101u * p.z + 131u;
}

uint seed(float4 p)
{
	return 19u * p.x + 47u * p.y + 101u * p.z + 131u * p.w + 173u;
}

uint fmix(uint h)
{
	h ^= h >> 16;
	h *= 0x85ebca6bu;
	h ^= h >> 13;
	h *= 0xc2b2ae35u;
	h ^= h >> 16;
	return h;
}

inline float remap(float value, float min1, float max1, float min2, float max2)
{
	float range0 = max1 - min1;
	float range1 = max2 - min2;
	return min2 + (value - min1) * range1 / range0;
}

float pulse(float k, float x)
{
	float h = k * x;
	return h * exp(1.0 - h);
}

float2 hash(float2 p)
{
	p = float2(dot(p,float2(127.1,311.7)), dot(p,float2(269.5,183.3)));
	return -1.0 + 2.0 * frac(sin(p) * 43758.5453123);
}

float noise(in float2 p)
{
	const float K1 = 0.366025404;
	const float K2 = 0.211324865;
	const float3 S = float3(70.0, 70.0, 70.0);

	float2 i = floor(p + (p.x + p.y) * K1);
	float2 a = p - i + (i.x + i.y) * K2;
	float2 o = a.x > a.y ? float2(1.0, 0.0) : float2(0.0, 1.0);
	float2 b = a - o + K2;
	float2 c = a - 1.0 + 2.0 * K2;

	float3 h = max(0.5 - float3(dot(a,a), dot(b,b), dot(c,c)), 0.0);
	h = h * h * h * h;

	float x = dot(a, hash(i        ));
	float y = dot(b, hash(i +   o));
	float z = dot(c, hash(i + 1.0));

	float3 n = h * float3(x, y, z);

	return dot(n, S);
}

float atanFast(float x)
{
	return x * (-0.1784f * abs(x) - 0.0663f * x * x + 1.0301f);
}

float smoothsq(float d, float x)
{
	return (1.0 - d) * 2.0 * atanFast(sin(x) / d) / PI;
}

float3 luma(float3 color)
{
	return dot(float3(0.299, 0.587, 0.114), color);
}

float bias(float x, float b)
{
	b = -log2(1.0 - b);
	return 1.0 - pow(1.0 - pow(x, 1.0 / b), b);
}

float InvEaseDual(float x, float k)
{
	k = clamp(k, 0.0001, 10000.0);
	x = 0.5 - x;
	float s = sign(x);
	x = clamp(abs(x) * 2.0, 0.0, 1.0);
	return 0.5 + 0.5 * s * x / (x * (k - 1.0) - k);
}

inline float opt(float predicate, float a, float b)
{
	return lerp(a, b, step(predicate, 0.5f));
}

float  msign(float  x) { return (sign(x) + 1.0) * 0.5 * 2.0 - 1.0; }
float2 msign(float2 v) { return (sign(v) + 1.0) * 0.5 * 2.0 - 1.0; }
float3 msign(float3 v) { return (sign(v) + 1.0) * 0.5 * 2.0 - 1.0; }
float4 msign(float4 v) { return (sign(v) + 1.0) * 0.5 * 2.0 - 1.0; }

half  msign(half  x) { return (sign(x) + 1.0) * 0.5 * 2.0 - 1.0; }
half2 msign(half2 v) { return (sign(v) + 1.0) * 0.5 * 2.0 - 1.0; }
half3 msign(half3 v) { return (sign(v) + 1.0) * 0.5 * 2.0 - 1.0; }
half4 msign(half4 v) { return (sign(v) + 1.0) * 0.5 * 2.0 - 1.0; }

half Progress(half progressMap, half edgeSize, half progress)
{
	return -(progressMap * (1.0 - edgeSize) - progress) / edgeSize;
}

float DistanceSq(float3 a, float3 b)
{
	const float3 diff = a - b;
	return dot(diff, diff);
}

float DistanceSq(float2 a, float2 b)
{
	const float2 diff = a - b;
	return dot(diff, diff);
}

float DistanceSq(float3 a)
{
	return dot(a, a);
}

float DistanceSq(float2 a)
{
	return dot(a, a);
}

half3 UnpackLightmap(half4 packedValue)
{
	#if UNITY_LIGHTMAP_RGBM_ENCODING
		return packedValue.rgb * pow(abs(packedValue.a), 2.2) * 34.493242;
	#elif UNITY_LIGHTMAP_DLDR_ENCODING
		return packedValue.rgb * 4.59;
	#else
		return packedValue.rgb;
	#endif
}

half GetGTClassicRimLight(float3 viewDirection, float3 normal, float smoothness)
{
	half nv = 1.0 - saturate(-dot(normal, viewDirection));
	nv = nv * nv * nv * nv * nv;
	half spec = lerp(0.01, 0.49 * smoothness, nv) + 0.01 * smoothness;
	return pow(max(spec,0.0), 1.1) * 0.86;
}

half3 GetGTClassicRimLightMetallic(float3 viewDirection, float3 normal, half3 albedo, float smoothness, float metallic)
{
	half nv = 1.0 - saturate(-dot(normal, viewDirection));
	nv = nv * nv * nv * nv * nv;
	half specularMultiplier = lerp(0.01, 0.49 * smoothness, nv) + 0.01 * smoothness;

	half3 defaultReflectionColor = half3(0.314, 0.396, 0.533);
	half3 reflectionColor = lerp(defaultReflectionColor, albedo, metallic);

	return specularMultiplier * reflectionColor;
}

inline float3 Posterize(float3 value, float3 steps)
{
	return floor(value / (1 / steps)) * (1 / steps);
}

inline float2 GetFragmentDelta(float2 uv, float4 texelSize)
{

	float2 dS = ddx(uv);
	float2 dT = ddy(uv);

	float2 centerUV = floor(uv * texelSize.zw) / texelSize.zw + (texelSize.xy / 2.0);
	float2 dUV = (centerUV - uv);

	float2x2 dST_dUV =
		float2x2( dT[1], -dT[0], -dS[1], dS[0] ) * ( 1.0f / (dS[0] * dT[1] - dT[0] * dS[1]) );

	float2 dST = mul(dST_dUV , dUV);
	return dST;
}

inline float3 TexelSnap(float3 posWS, float2 dST)
{
	float3 dXYZ_dS = ddx(posWS);
	float3 dXYZ_dT = ddy(posWS);

	float3 dXYZ = dXYZ_dS * dST[0] + dXYZ_dT * dST[1];

	dXYZ = clamp(dXYZ, -1, 1);

	return posWS + dXYZ;
}

inline float2 GetAntiAliasUV(float2 uv, float4 texelSize, float bias = 0.5)
{
	float2 texel_c = uv * texelSize.zw;
	float2 half_w = 0.5 * fwidth(texel_c);
	float2 floor_c = floor(texel_c - bias) + bias;
	float2 term = smoothstep(bias - half_w, bias + half_w, texel_c - floor_c);
	return (floor_c + term) * texelSize.xy;
}

inline float4 qmul(float4 q1, float4 q2)
{
    return float4
	(
        q2.xyz * q1.w + q1.xyz * q2.w + cross(q1.xyz, q2.xyz),
        q1.w * q2.w - dot(q1.xyz, q2.xyz)
    );
}

float3x3 Euler3x3(float3 v)
{
	float sx, cx;
	float sy, cy;
	float sz, cz;

	sincos(v.x, sx, cx);
	sincos(v.y, sy, cy);
	sincos(v.z, sz, cz);

	float3 row1 = float3(sx*sy*sz + cy*cz, sx*sy*cz - cy*sz, cx*sy);
	float3 row3 = float3(sx*cy*sz - sy*cz, sx*cy*cz + sy*sz, cx*cy);
	float3 row2 = float3(cx*sz, cx*cz, -sx);

	return float3x3(row1, row2, row3);
}

inline float3 RotateByEuler(float3 v, float3 euler)
{
	return mul(Euler3x3(euler), v);
}

inline float3 RotateVector(float3 v, float4 q)
{
    float4 q_c = q * float4(-1, -1, -1, 1);
    return qmul(q, qmul(float4(v, 0), q_c)).xyz;
}

inline float3 RotateByQuat(float3 v, float4 q)
{
	float3 uv  = cross(q.xyz,  v);
	float3 uuv = cross(q.xyz, uv);

	uv  *= 2.0f * q.w;
	uuv *= 2.0f;

	return v - uv + uuv;
}

inline float3 EulerToDir(float x, float y)
{
	return float3
	(
		cos(x) * sin(y),
		sin(x),
		cos(x) * cos(y)
	);
}

inline float3 BoxProject(float3 refDirWS, float3 posWS, float3 cubeCenter, float3 boxMin, float3 boxMax)
{
    refDirWS = normalize(refDirWS);

    #if 0

        float3 _max = (boxMax.xyz - posWS) / refDirWS;
        float3 _min = (boxMin.xyz - posWS) / refDirWS;

        float3 _minMax = (refDirWS > 0.0f) ? _max : _min;

    #else

        float3 _max = (boxMax.xyz - posWS);
        float3 _min = (boxMin.xyz - posWS);

        float3 select = step (float3(0,0,0), refDirWS);
        float3 _minMax = lerp (_max, _min, select);

        _minMax /= refDirWS;

    #endif

    float fa = min(min(_minMax.x, _minMax.y), _minMax.z);

    posWS -= cubeCenter.xyz;
    refDirWS = posWS + refDirWS * fa;

    return refDirWS;
}

inline float3 RotateAboutAxis(float3 v, float3 axis, float degrees)
{
    degrees = radians(degrees);

    float s = sin(degrees);
    float c = cos(degrees);
    float omc = 1.0 - c;

    axis = normalize(axis);

    float3x3 rot =
    {   omc * axis.x * axis.x + c, omc * axis.x * axis.y - axis.z * s, omc * axis.z * axis.x + axis.y * s,
        omc * axis.x * axis.y + axis.z * s, omc * axis.y * axis.y + c, omc * axis.y * axis.z - axis.x * s,
        omc * axis.z * axis.x - axis.y * s, omc * axis.y * axis.z + axis.x * s, omc * axis.z * axis.z + c
    };

    return mul(rot,  v);
}

inline float2 RotateUV_Degrees(float2 uv, float2 pivot, float speed, float animate)
{
    float rot = radians(speed * -1.0);

    if (animate == 1.)
    	rot *= _Time.y;

    float sinX = sin(rot);
    float cosX = cos(rot);
    float sinY = sin(rot);

    float2x2 m = float2x2(cosX, -sinX, sinY, cosX);

    uv -= pivot;
    uv = mul(uv, m);
    uv += pivot;

    return uv;
}

inline float2 WaveWarpUV(float2 uv, float amplitude, float frequency, float scale)
{
    float aspect = _ScreenParams.y / _ScreenParams.x;
    float2 amp = float2(aspect * amplitude, amplitude) / scale;

    float2 uv2  = (uv - 0.5) * (1.0 - abs(amp) * 2.0) + 0.5;
    float2 warp = (float2((uv2.y - 0.5) * aspect, uv2.x - 0.5) * scale + _Time.y * frequency) * PI;

    uv2 += float2(sin(warp.x), sin(warp.y)) * amp;
    return uv2;
}

inline float2 ToRadialCoords(float3 coords)
{
    coords = normalize(coords);

    #if 0
        float lon = atan2(coords.z, coords.x) * INV_TWO_PI;
    #else


        float lon_A = atan2(coords.z, coords.x) * INV_TWO_PI;
        float lon_B = frac(lon_A);

        float lon = fwidth(lon_A) < fwidth(lon_B) - 0.001 ? lon_A : lon_B;
    #endif

    float lat = acos(coords.y) / PI;

    return -float2( lon , lat );
}

inline float3 RotateAroundY_Degrees(float3 vertex, float degrees)
{
    float alpha = degrees * PI / 180.0;
    float sina, cosa;

    sincos(alpha, sina, cosa);
    float2x2 m = float2x2(cosa, -sina, sina, cosa);

    return float3(mul(m, vertex.xz), vertex.y).xzy;
}

inline float RemapValue(float value, float2 inMinMax, float2 outMinMax)
{
    float inRange = inMinMax.y - inMinMax.x;
    float outRange = outMinMax.y - outMinMax.x;
    return outMinMax.x + (value - inMinMax.x) * outRange / inRange;
}

inline float ComputePerPixelHeightDisplacement(float2 texOffsetCurrent, float lod, float2 uv, TEXTURE2D_PARAM(heightTexture, heightSampler))
{
	return SAMPLE_TEXTURE2D_LOD(heightTexture, heightSampler, uv + texOffsetCurrent, lod).r;
}

inline float2 ParallaxOcclusionMapping(float lod, float lodThreshold, int numSteps, float3 viewDirTS, float2 uv, out float outHeight, TEXTURE2D_PARAM(heightTexture, samplerState))
{
	float3 clipCoords = 0;

    float stepSize = 1.0 / (float) numSteps;

    float2 parallaxMaxOffsetTS = (viewDirTS.xy / -viewDirTS.z);
    float2 texOffsetPerStep = stepSize * parallaxMaxOffsetTS;

    float2 texOffsetCurrent = float2(0.0, 0.0);
    float prevHeight = ComputePerPixelHeightDisplacement(texOffsetCurrent, lod, uv, TEXTURE2D_ARGS(heightTexture, samplerState));
    texOffsetCurrent += texOffsetPerStep;

    float currHeight = ComputePerPixelHeightDisplacement(texOffsetCurrent, lod, uv, TEXTURE2D_ARGS(heightTexture, samplerState));
    float rayHeight = 1.0 - stepSize;

    for (int stepIndex = 0; stepIndex < numSteps; ++stepIndex)
    {
        if (currHeight > rayHeight) break;

        prevHeight = currHeight;
        rayHeight -= stepSize;
        texOffsetCurrent += texOffsetPerStep;

        currHeight = ComputePerPixelHeightDisplacement(texOffsetCurrent, lod, uv , TEXTURE2D_ARGS(heightTexture, samplerState)) * ( 1 - clipCoords.z );
    }


	#if 1

	    float pt0 = rayHeight + stepSize;
	    float pt1 = rayHeight;

	    float delta0 = pt0 - prevHeight;
	    float delta1 = pt1 - currHeight;

	    float delta;
	    float2 offset;

	    for (int i = 0; i < 3; ++i)
	    {
	        float intersectionHeight = (pt0 * delta1 - pt1 * delta0) / (delta1 - delta0);

		    offset = (1 - intersectionHeight) * texOffsetPerStep * numSteps;

	        currHeight = ComputePerPixelHeightDisplacement(offset, lod, uv, TEXTURE2D_ARGS(heightTexture, samplerState));

	        delta = intersectionHeight - currHeight;

	        if (abs(delta) <= 0.01) break;

	        if (delta < 0.0)
	        {
	            delta1 = delta;
	            pt1 = intersectionHeight;
	        }
	        else
	        {
	            delta0 = delta;
	            pt0 = intersectionHeight;
	        }
	    }

	#else

		#if 0

		    float pt0 = rayHeight + stepSize;
		    float pt1 = rayHeight;

		    float delta0 = pt0 - prevHeight;
		    float delta1 = pt1 - currHeight;

		    float intersectionHeight = (pt0 * delta1 - pt1 * delta0) / (delta1 - delta0);
		    float2 offset = (1 - intersectionHeight) * texOffsetPerStep * numSteps;

		#else

		    float delta0 = currHeight - rayHeight;
		    float delta1 = (rayHeight + stepSize) - prevHeight;

		    float ratio = delta0 / (delta0 + delta1);
		    float2 offset = texOffsetCurrent - ratio * texOffsetPerStep;

		#endif

	    currHeight = ComputePerPixelHeightDisplacement(offset, lod, uv, TEXTURE2D_ARGS(heightTexture, samplerState));

	#endif

    outHeight = currHeight;

    offset *= (1.0 - saturate(lod - lodThreshold));

    return offset;
}

inline float2 ToPlanarParallaxUVs(float2 uv, float3 viewDirTS, float amplitude)
{
	return uv + viewDirTS.xy / -viewDirTS.z * amplitude * 0.01;
}

inline float2 GetParallaxUVs(float2 uv, float3 viewDirTS, int steps, float amplitude, TEXTURE2D_PARAM(heightMap, samplerState))
{
	float3 viewDir = viewDirTS;
	float maxHeight = amplitude * 0.01;
	float outHeight;

	float3 viewDirUV = normalize(float3(viewDir.xy * maxHeight, viewDir.z));
	float2 parallaxUV = uv + ParallaxOcclusionMapping(0, 0, steps, viewDirUV, uv, outHeight, TEXTURE2D_ARGS(heightMap, samplerState));

	return parallaxUV;
}

inline float3 GetFlatNormal(float3 position)
{
	float3 dx = ddx(position);
	float3 dy = ddy(position);
	return normalize(cross(dy, dx));
}

inline half3 GetGTClassicSpecularFaceted(float3 viewDir, float3 pos, float smoothness)
{
	float3 normal = GetFlatNormal(pos);

	half nv = 1.0 - saturate(-dot(normal, viewDir));
	nv = nv * nv * nv * nv * nv;
	half specularMultiplier = lerp(0.01, 0.49 * smoothness, nv) + 0.01 * smoothness;
	return specularMultiplier * half3(0.314, 0.396, 0.533);
}

inline float3 LavaBlobEffect(float3 baseColor, float speed, float2 uv, TEXTURE2D_PARAM(maskMap, maskSampler), TEXTURE2D_PARAM(gradMap, gradSampler))
{
	float lvT = _Time.y * speed;

	float2 lUV1 = uv + float2( -0.02,  0.16) * lvT;
	float2 lUV2 = uv + float2(  0.00, -0.12) * lvT;
	float2 lUV3 = uv + float2( -0.04,  0.08) * lvT;
	float2 lUV4 = uv + float2(  0.06,  0.00) * lvT;

	float lvR = SAMPLE_TEXTURE2D(maskMap, maskSampler, lUV1).r;
	float lvG = SAMPLE_TEXTURE2D(maskMap, maskSampler, lUV2).g;
	float lvB = SAMPLE_TEXTURE2D(maskMap, maskSampler, lUV3).b;
	float lvA = SAMPLE_TEXTURE2D(maskMap, maskSampler, lUV4).a;

	float lvM = saturate(lvR + lvG + lvB + lvA);

	float shadow = Blend_Screen(lvR, lvG);
	shadow = Blend_Screen(shadow, lvB);
	shadow = max(shadow, lvA);

	lvM = lerp(lvM + shadow, lvM * shadow, 0.5);

	float bw = baseColor.r + baseColor.g + baseColor.b / 3.;

	lvM = RemapValue(lvM, float2(0.52, 1.0), float2(0.0, 1));
	lvM = max(bw, lvM * 1);

	float3 col = SAMPLE_TEXTURE2D(gradMap, gradSampler, float2(lvM, 0.)).rgb;
	return col;
}

inline half3 GammaToLinear(half3 sRGB)
{
	return sRGB * (sRGB * (sRGB * 0.305306011h + 0.682171111h) + 0.012522878h);
}

inline half3 LinearToGamma(half3 linRGB)
{
	linRGB = max(linRGB, half3(0.h, 0.h, 0.h));
	return max(1.055h * pow(linRGB, 0.416666667h) - 0.055h, 0.h);
}

inline float NoiseWhite(float3 p3)
{
	const float HSCALE = 443.8975;
	p3  = frac(p3 * HSCALE);
	p3 += dot(p3, p3.yzx + 19.19);
	return frac((p3.x + p3.y) * p3.z);
}

inline float DitherBlue(float2 screenUV, float alpha, float time = 0)
{
	float2 uv = screenUV.xy / _GT_BlueNoiseTex_WH.w * _ScreenParams.xy;
	float4 tex = SAMPLE_TEXTURE2D(_GT_BlueNoiseTex, sampler_GT_BlueNoiseTex, uv);

	float blue = LinearToGamma(tex.rgb).r;
	blue = frac(blue + time);

	float dither = step(1 - alpha, blue);
	return dither;
}

inline float2 TileAndOffset(float2 uv, float2 tiling, float2 offset)
{
	return uv * tiling + offset;
}

inline float2 CalcWorldSpaceUV(float3 posWS, float3 normalWS)
{
	float3 n = normalWS;

	float3 v_dir = float3(0, 0, 1);

	if(abs(n.y) < 1.0f)
	{
		v_dir = normalize(float3(0, 1, 0) - n.y * n);
	}

	float3 u_dir = normalize(cross(n, v_dir));

	return float2(dot(posWS, u_dir), dot(posWS, v_dir));
}

float2 FilterNiceUV(float2 uv, float2 texelSize, float resFactor = 1.0f)
{
	float res = float(texelSize.x);
	uv = uv * res + 0.5;

	float2 iuv = floor(uv);
	float2 fuv = frac(uv);

	uv = iuv + fuv * fuv * (3.0 - 2.0 * fuv);
	uv = (uv - 0.5) / res * resFactor;

	return uv;
}

inline half3 BoxBlur(float2 uv, half samples, half radius, TEXTURE2D_PARAM(tex, sampler_tex))
{
	half3 sum = 0.0h;

	for (int i = -samples; i < samples; i++)
	{
		for (int j = -samples; j < samples; j++)
		{
			float2 box_uv = uv + half2(i, j) * (radius/samples);
			half3 box = SAMPLE_TEXTURE2D(tex, sampler_tex, box_uv).xyz;
			sum += box / pow(samples * 2.0h, 2.0h);
		}
	}

	return sum;
}

inline float2 QuantizeUV(float2 uv, float2 size, float2 step)
{
	const float2 factor = size / step;
	return floor(uv * factor) / factor;
}

inline half3 GridEffect(float2 uv, float t, float2 res, float3 fgCol, float3 bgCol)
{
	uv *= res;
	float3 col = 1.;
	float term = (1. - distance(fmod(uv, float2(1, 1)), float2(0.5, 0.5))) * 1;
	col *= term;
	col *= lerp(bgCol, fgCol / 0.125, t * pow(term, 3));
	return col;
}

inline float3 RadialUVToRayDir(float2 uv)
{
	float2 v = PI * ( float2(1.5, 1.0) - float2(2.,1.) * uv );
	return float3
	(
		sin(v.y) * cos(v.x),
		cos(v.y),
		sin(v.y) * sin(v.x)
	);
}

inline float VertexWaveMask(float3 pos, float3 dir_mask, float4 sphere_mask, float scale, out float dir_pos, float offset = 0, float2 smooth_step = float2(0,1))
{
	float vw_mask = dot(normalize(dir_mask.xyz), pos);
	float vw_scale = 1.0 / scale;
	dir_pos = vw_mask;

	vw_mask = ((vw_mask + 0.5 + offset) * vw_scale) + (1.0 - vw_scale * 0.5) - 0.5;
	vw_mask = smoothstep(smooth_step.x, smooth_step.y, vw_mask);

	float sph_mask = distance(pos, sphere_mask.xyz) - sphere_mask.w;
	sph_mask = Smootherstep(0.5, 0.66, saturate(sph_mask * sph_mask));
	vw_mask = sphere_mask.w == 0 ? vw_mask : Blend_Darken(vw_mask, (1.0 - sph_mask));

	return vw_mask;
}

inline float SpecularHighlight(float3 lightDir, float3 normal, float3 viewDir, float power = 16, float intensity = 1)
{
	float3 halfDir = normalize(lightDir + viewDir);
	float term = dot(normal, halfDir);
	float spec = pow(max(term, 0.0), power) * intensity;
	return spec;
}

float sdf_box_round(float3 pos, float3 size, float radius)
{
	float3 q = abs(pos) - size + radius;

	float outside = length(max(q,0.0));
	float inside = min(max(q.x,max(q.y,q.z)),0.0);

	return outside + inside - radius;
}

float sdf_sphere(float3 pos, float radius)
{
	return length(pos) - radius;
}


float SDFSmoothMerge(float signedDist1, float signedDist2, float radius){
	float2 intersection = float2(signedDist1 - radius, signedDist2 - radius);
	intersection = min(intersection, 0);
	float insideDistance = -length(intersection);
	float simpleUnion = min(signedDist1, signedDist2);
	float outsideDistance = max(simpleUnion, radius);
	return  insideDistance + outsideDistance;
}



#endif

        CBUFFER_START(UnityPerMaterial)
#ifndef GT_UBER_CBUFFER_INCLUDE
#define GT_UBER_CBUFFER_INCLUDE


half4 _GChannelColor;
half4 _BChannelColor;
half4 _AChannelColor;

half _TexMipBias;

float4 _BaseMap_ST;
float4 _BaseMap_WH;
int _BaseMap_AtlasSlice;
half4 _BaseColor;

float4 _MaskMap_WH;
float4 _MaskMap_ST;

int _TexelSnap_Factor;

float3 _SpecularDir;
half4 _SpecularColor;
float2 _SpecularPowerIntensity;
int _SpecularUseDiffuseColor;

half4 _AlphaDetail_ST;
half _AlphaDetail_Opacity;
float _AlphaDetail_WorldSpace;

int _WeatherMap_AtlasSlice;
half _WeatherMapDissolveEdgeSize;

half4 _EmissionColor;
int _EmissionMap_AtlasSlice;
half _EmissionMaskByBaseMapAlpha;
float3 _EmissionUVScrollSpeed;
half _EmissionDissolveProgress;
float3 _EmissionDissolveAnimation;
half _EmissionDissolveEdgeSize;
half _EmissionIntensityInDynamic;

float4 _InnerGlowParams;
float3 _InnerGlowColor;
int _InnerGlowSine;
int _InnerGlowTap;
float _InnerGlowSinePeriod;
float _InnerGlowSinePhaseShift;

half _Cutoff;

half4 _SpecColor;
half _Smoothness;
half _Metallic;
half _Surface;

half _RotateAngle;
half _RotateAnim;

half _CrystalPower;
half4 _CrystalRimColor;

half4 _ReflectTint;
half4 _ReflectOffset;
half4 _ReflectScale;
half _ReflectRotate;
half _ReflectExposure;
half _ReflectOpacity;
half3 _ReflectBoxCubePos;
half3 _ReflectBoxSize;
half3 _ReflectBoxRotation;

int2 _UvShiftSteps;
int2 _UvShiftOffset;
half2 _UvShiftRate;

half _WaveScale, _WaveAmplitude, _WaveFrequency;

half _LiquidFill, _LiquidSwayX, _LiquidSwayY;
half4 _LiquidFillNormal;
half4 _LiquidSurfaceColor;
half4 _LiquidPlaneNormal, _LiquidPlanePosition;

int _DeformMap_AtlasSlice;
float _DeformMapIntensity;
float _DeformMapMaskByVertColorRAmount;
float2 _DeformMapScrollSpeed;
float2 _DeformMapUV0Influence;
float3 _DeformMapObjectSpaceOffsetsU;
float3 _DeformMapObjectSpaceOffsetsV;
float3 _DeformMapWorldSpaceOffsetsU;
float3 _DeformMapWorldSpaceOffsetsV;
float4 _RotateOnYAxisBySinTime;

float3 _VertexFlapAxis;
float2 _VertexFlapDegreesMinMax;
float _VertexFlapSpeed;
float _VertexFlapPhaseOffset;

float4 _VertexWaveParams;
float4 _VertexWaveFalloff;
float _VertexWavePhaseOffset;
float4 _VertexWaveEnd;
float4 _VertexWaveSphereMask;
int2 _VertexWaveAxes;

float4 _VertexRotateAngles;

half _ParallaxAmplitude;
int _ParallaxAABias;
half2 _ParallaxSamplesMinMax;

int _GreyZoneException;

half4 _Color;

int _DayNightLightmapArray_AtlasSlice;

float4 _EyeTileOffsetUV;
float _EyeOverrideUV;
float4 _EyeOverrideUVTransform;

int _MouthMap_AtlasSlice;
float4 MouthTexture_ST;
float4 _MouthMap_ST;

int _ZFightOffset;

#endif
        CBUFFER_END

    ENDHLSL

    Properties
    {
        [Enum(GTShaderTransparencyMode)] _TransparencyMode ("Transparency Mode", Integer) = 0
        _Cutoff ("Alpha Cutoff", Range(0.0, 1.0)) = 0.5

        [Space]
        [Enum(GTShaderColorSource)] _ColorSource ("Color Source", Integer) = 0
        [MainColor] _BaseColor ("Base Color", Color) = (1.0, 1.0, 1.0, 1.0)
        _GChannelColor ("G Channel Color", Color) = (1.0, 1.0, 1.0, 1.0)
        _BChannelColor ("B Channel Color", Color) = (1.0, 1.0, 1.0, 1.0)
        _AChannelColor ("A Channel Color", Color) = (1.0, 1.0, 1.0, 1.0)

        _TexMipBias ("Texture Mip Bias", Float) = 0

        [MainTexture] _BaseMap ("Base Map", 2D) = "white" {}
        [TexelSizeFor(_BaseMap)] _BaseMap_WH ("Base Map Texel Size", Vector)  = (0,0,0,0)
        [Toggle(_TEXEL_SNAP_UVS)] _TexelSnapToggle("Texel Snap", Float) = 0
        _TexelSnap_Factor("Texel Snap Factor", Range(1, 16)) = 1
        [Enum(GTShaderUVSource)] _UVSource ("UV Source", Integer) = 0

        [Toggle(_ALPHA_DETAIL_MAP)] _AlphaDetailToggle ("Base Map Alpha Detail", Float) = 0
        _AlphaDetail_ST("Alpha Detail - Tile and Offset", Vector) = (1,1,0,0)
        _AlphaDetail_Opacity("Alpha Detail - Opacity", Range(0,1)) = 1
        [Toggle] _AlphaDetail_WorldSpace("Alpha Detail - World Space UVs", Float) = 0

        [Space]
        [Toggle(_MASK_MAP_ON)] _MaskMapToggle ("Use Mask Map", Float) = 0
        _MaskMap ("Mask Map", 2D) = "white" {}
        [TexelSizeFor(_MaskMap)] _MaskMap_WH ("Mask Map Texel Size", Vector) = (0,0,0,0)

        [Toggle(_FX_LAVA_LAMP)] _LavaLampToggle ("Lava Lamp FX", Float) = 0

        [Space]
        [Toggle(_GRADIENT_MAP_ON)] _GradientMapToggle("Use Gradient Map", Float) = 0
        [NoScaleOffset] _GradientMap ("Gradient Map", 2D) = "white" {}

        [Space]
        [Toggle(_MAINTEX_ROTATE)] _DoTextureRotation ("Rotate Base Texture", Float) = 0
        _RotateAngle ("Degrees", Float) = 0
        [Toggle] _RotateAnim ("Animate", Float) = 0

        [Space]
        [Toggle(_UV_WAVE_WARP)] _UseWaveWarp  ("Wave Warp UVs", Float) = 0
        _WaveAmplitude ("Wave Amplitude", Float) = 0.02
        _WaveFrequency ("Wave Frequency", Float) = 1
        _WaveScale ("Wave Scale", Float) = 12
        _WaveTimeScale ("Wave Timescale", Float) = 1

        [Toggle(_USE_WEATHER_MAP)] _UseWeatherMap ("Use Weather Map", Float) = 0
        [NoScaleOffset] _WeatherMap ("Weather Map", 2D) = "grey" {}
        _WeatherMapDissolveEdgeSize ("Weather Dissolve Edge Size", Range(0.0001, 1.0)) = 0.1

        [Space]
        [Toggle(_REFLECTIONS)] _ReflectToggle ("Reflections", Float) = 0
        [Toggle(_REFLECTIONS_BOX_PROJECT)] _ReflectBoxProjectToggle("Box Projection", Float) = 0
        [Vec3] _ReflectBoxCubePos("Box Project Cube Origin", Vector) = (0,0,0,1)
        [Vec3] _ReflectBoxSize("Box Size", Vector) = (1,1,1,1)
        [HideInInspector] [Vec3] _ReflectBoxRotation("Box Rotation", Vector) = (0, 0, 0, 1)
        [Toggle(_REFLECTIONS_MATCAP)] _ReflectMatcapToggle ("Matcap", Float) = 0
        [Toggle(_REFLECTIONS_MATCAP_PERSP_AWARE)] _ReflectMatcapPerspToggle ("Matcap - View Align", Float) = 1
        [Toggle(_REFLECTIONS_USE_NORMAL_TEX)] _ReflectNormalToggle ("Use Normal Map", Float) = 0
        [NoScaleOffset] _ReflectTex ("Reflection Map", 2D) = "gray" {}
        [NoScaleOffset] _ReflectNormalTex("Normal Map", 2D) = "black" {}
        [Toggle(_REFLECTIONS_ALBEDO_TINT)] _ReflectAlbedoTint ("Tint by Albedo", Float) = 0
        _ReflectTint ("Tint", Color) = (1, 1, 1, 1)
        _ReflectOpacity ("Opacity", Range(0, 1)) = 1
        _ReflectExposure ("Exposure", Range(1, 16)) = 1
        [Vec3] _ReflectOffset ("Shift", Vector) = (0,0,0,0)
        [Vec2] _ReflectScale ("Scale", Vector) = (1, 1, 1, 1)
        _ReflectRotate ("Rotation", Range(0, 360)) = 0

        [Space]
        [Toggle(_HALF_LAMBERT_TERM)] _HalfLambertToggle("Half Lambert", Float) = 0

        [Space]
        [Toggle] _ZFightOffset("Z-Fighting Offset", Integer) = 0

        [Space]
        [Toggle(_PARALLAX_PLANAR)] _ParallaxPlanarToggle("Planar Parallax", Float) = 0


        [Space]
        [Toggle(_PARALLAX)] _ParallaxToggle("Parallax Occlusion Mapping", Float) = 0
        [Toggle(_PARALLAX_AA)] _ParallaxAAToggle("Parallax AA", Float) = 0
        _ParallaxAABias("Parallax AA Bias", Range(0, 255)) = 127
        [NoScaleOffset] _DepthMap ("Parallax Depth Map", 2D) = "gray" {}
        _ParallaxAmplitude ("Parallax Strength", Float) = 8.16
        [Vec2] _ParallaxSamplesMinMax ("Parallax Samples Min Max", Vector) = (4, 64, 0, 0)

        [Space]
        [Toggle(_UV_SHIFT)] _UvShiftToggle ("UV Shift", Float) = 0
        [Vec2] _UvShiftSteps("Steps", Vector) = (1,1,0,0)
        [Vec2] _UvShiftRate("Rate", Vector) = (0,0,0,0)
        [Vec2] _UvShiftOffset("Offset", Vector) = (0,0,0,0)

        [Space]
        [Toggle(_GRID_EFFECT)] _UseGridEffect("Grid Effect", Float) = 0

        [Space]
        [Toggle(_CRYSTAL_EFFECT)] _UseCrystalEffect ("Crystal Effect", Float) = 0
        _CrystalPower("Crystal Power", Float) = 0.32
        _CrystalRimColor("Crystal Rim Color", Color) = (0.382, 0.382, 0.382, 1.0)

        [Space]
        [Toggle(_LIQUID_VOLUME)] _LiquidVolume ("Liquid Volume", Float) = 0
        _LiquidFill ("Fill Amount", Range(-2, 2)) = 0.86
        _LiquidFillNormal("Fill Normal", Vector) = (0, 1, 0, 1)
        _LiquidSurfaceColor ("Surface Color", Color) = (0, 1, 0, 1)
        _LiquidSwayX ("Sway X", Range(-1, 1)) = 0
        _LiquidSwayY ("Sway Y", Range(-1, 1)) = 0

        [Space]
        [Toggle(_LIQUID_CONTAINER)] _LiquidContainer("Liquid Container (Legacy)", Float) = 0
        _LiquidPlanePosition("Plane Position", Vector) = (0, 0, 0, 1)
        _LiquidPlaneNormal("Plane Normal", Vector) = (0, -1, 0, 1)

        [Space]
        [Toggle(_VERTEX_ANIM_FLAP)] _VertexFlapToggle("Vertex Flap Animation", Float) = 0
        [Vec3] _VertexFlapAxis("Flap Axis (Local Space)", Vector) = (0, 1, 0, 1)
        [Vec2] _VertexFlapDegreesMinMax("Flap Degrees Min Max", Vector) = (-20.0, 60.0, 1, 1)
        _VertexFlapSpeed("Flap Speed", Float) = 1
        _VertexFlapPhaseOffset("Flap Phase Offset", Float) = 0

        [Space]
        [Toggle(_VERTEX_ANIM_WAVE)] _VertexWaveToggle("Vertex Wave Animation", Float) = 0
        [Toggle(_VERTEX_ANIM_WAVE_DEBUG)] _VertexWaveDebug("Vertex Wave Debug", Float) = 0
        _VertexWaveEnd("Wave Direction", Vector) = (0, 0, 0, 1)
        _VertexWaveParams("Wave Parameters", Vector) = (1, 1, 1, 16)
        _VertexWaveFalloff("Wave Falloff", Vector) = (0,1,0,0)
        _VertexWaveSphereMask("Wave Sphere Mask", Vector) = (0,0,0,0)
        _VertexWavePhaseOffset("Wave Phase Offset", Float) = 0
        [Vec2] _VertexWaveAxes("Wave Axes", Vector) = (0, 1, 0, 0)

        [Space]
        [Toggle(_VERTEX_ROTATE)] _VertexRotateToggle("Vertex Rotation", Float) = 0
        _VertexRotateAngles("Vertex Rotation Amount", Vector) = (0,0,0,0)
        [Toggle] _VertexRotateAnim("Vertex Rotation - Animate", Float) = 0

        [Space]
        [Toggle(_VERTEX_LIGHTING)] _VertexLightToggle("Vertex Lighting", Float) = 0

        [Space]
        [Toggle(_INNER_GLOW)] _InnerGlowOn("Inner Glow", Float) = 0
        _InnerGlowColor("Inner Glow Color", Color) = (1, 0.1, 0.47, 1)
        _InnerGlowParams("Inner Glow Settings", Vector) = (0,0,0,1)
        [Toggle] _InnerGlowTap("Inner Glow Tap Effect", Float) = 0
        [Toggle] _InnerGlowSine("Inner Glow Sine", Float) = 0
        _InnerGlowSinePeriod("Inner Glow Sine Period (seconds)", Float) = 1
        _InnerGlowSinePhaseShift("Inner Glow Sine Phase Shift", Float) = 0

        [Space]
        [Toggle(_STEALTH_EFFECT)] _StealthEffectOn("Stealth Effect", Float) = 0

        [Space]
        [Toggle(_EYECOMP)] _UseEyeTracking ("Use Eye Tracking", Float) = 0
        _EyeTileOffsetUV ("EyeTilingOffset", Vector) = (1.0,1.0,0.0,0.0)
        [HideInInspector]_EyeOverrideUV ("Override UV", float) = 0
        [HideInInspector]_EyeOverrideUVTransform ("Override UV Transform", Vector) = (1.0,1.0,0.0,0.0)

        [Space]
        [Toggle(_MOUTHCOMP)] _UseMouthFlap ("Use Mouth Flap", Float) = 0
        _MouthMap ("Mouth Texture", 2D) = "white" {}

        [Space]
        [Toggle(_USE_VERTEX_COLOR)] _UseVertexColor ("Use Vertex Color", Float) = 0
        [Toggle(_WATER_EFFECT)] _WaterEffect ("Water Effect", Float) = 0
        [Toggle(_HEIGHT_BASED_WATER_EFFECT)] _HeightBasedWaterEffect ("Partial Water Effect", Float) = 0
        [Toggle(_WATER_CAUSTICS)] _WaterCaustics ("Water Caustics", Float) = 0

        [Space]
        [Toggle(_USE_DAY_NIGHT_LIGHTMAP)] _UseDayNightLightmap ("Use Day/Night Lightmap", Float) = 0

        [Space]
        [Toggle(_GT_RIM_LIGHT)] _UseSpecular ("Rim Light", Float) = 0
        [Toggle(_GT_RIM_LIGHT_USE_ALPHA)] _UseSpecularAlphaChannel ("Rim Light - Mask By Diffuse Alpha", Float) = 0
        _Smoothness("Rim Light Smoothness", Range(0.0, 1.0)) = 0.0

        [Space]
        [Toggle(_SPECULAR_HIGHLIGHT)] _UseSpecHighlight ("Specular Highlight", Float) = 0
        [Vec3] _SpecularDir ("Specular Direction", Vector) = (0, -1, 0, 0)
        [Vec2] _SpecularPowerIntensity ("Specular Power / Intensity", Vector) = (16.0,1.0,0,0)
        _SpecularColor ("Specular Color", Color) = (1, 1, 1, 1)
        [Toggle] _SpecularUseDiffuseColor ("Tint By Diffuse", Int) = 0

        [Space]
        [Toggle(_EMISSION)] _EmissionToggle ("Emission", Float) = 0
        [HDR] _EmissionColor("Emission Color", Color) = (0.0, 0.0, 0.0, 0.0)
        [NoScaleOffset] _EmissionMap("Emission Map", 2D) = "white" {}
        _EmissionMaskByBaseMapAlpha("Emission - Mask Influence By Base Map Alpha", Range(0.0, 1.0)) = 1.0
        [Vec3] _EmissionUVScrollSpeed("Emission - UV Scroll Speed & Scale", Vector) = (0.0, 0.0, 1.0, -0.0)
        _EmissionDissolveProgress("Emission - Dissolve Progress", Range(0.0, 1.0)) = 1.0
        [Vec2] _EmissionDissolveAnimation("Emission - Dissolve Anim", Vector) = (0.0, 1.0, -0.0, -0.0)
        _EmissionDissolveEdgeSize("Emission - Dissolve Edge Size", Range(0.0001, 1.0)) = 0.1
        _EmissionIntensityInDynamic("Emission - Intensity In Dynamic Light", Range(0.0, 1.0)) = 0.0
        [Toggle(_EMISSION_USE_UV_WAVE_WARP)] _EmissionUseUVWaveWarp("Emission - Use UV Wave Warp", Float) = 0.0

        [Space]
        [Toggle] _GreyZoneException("Grey Zone Exception", Float) = 0

        [Space]
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Int) = 2

        [IntRange] _StencilReference("Stencil Reference", Range(0 , 255)) = 0
        [Enum(UnityEngine.Rendering.CompareFunction)] _StencilComparison("Stencil Comparison", Float) = 0
        [Enum(UnityEngine.Rendering.StencilOp)] _StencilPassFront("Stencil Pass Front", Float) = 0

        [Space]
        [Toggle(_USE_DEFORM_MAP)] _USE_DEFORM_MAP("Use Deform Map", Int) = 0
        [NoScaleOffset] _DeformMap("Deform Map", 2D) = "gray" {}
        _DeformMapIntensity("Deform Map Intensity", Float) = 1.0
        _DeformMapMaskByVertColorRAmount("Deform Map Mask By Vertex Color R Amount", Float) = 1.0
        [Vec2] _DeformMapScrollSpeed("Deform Map Scroll Speed", Vector) = (1.0, 1.0, -0, -0)
        [Vec2] _DeformMapUV0Influence("Deform Map UV0 Influence", Vector) = (1.0, 1.0, -0, -0)
        [Vec3] _DeformMapObjectSpaceOffsetsU("Deform Map Object Space Offsets U", Vector) = (0.0, 0.0, 0.0, -0)
        [Vec3] _DeformMapObjectSpaceOffsetsV("Deform Map Object Space Offsets V", Vector) = (0.0, 0.0, 0.0, -0)
        [Vec3] _DeformMapWorldSpaceOffsetsU("Deform Map World Space Offsets U", Vector) = (0.0, 0.0, 0.0, -0)
        [Vec3] _DeformMapWorldSpaceOffsetsV("Deform Map World Space Offsets V", Vector) = (0.0, 0.0, 0.0, -0)
        _RotateOnYAxisBySinTime("Rotate By Sine of Time (t/8, t/4, t/2, t)", Vector) = (0.0, 0.0, 0.0, 0.0)


        [Space]
        [Toggle(_USE_TEX_ARRAY_ATLAS)] _USE_TEX_ARRAY_ATLAS ("Debug/Use Tex Array Atlas", Int) = 0
        [NoScaleOffset] _BaseMap_Atlas ("Debug/Base Map - Atlas", 2DArray) = "" {}
        _BaseMap_AtlasSlice ("Debug/Base Map - Atlas Slice", Int) = 0
        [Enum(GTAtlasSliceSource)] _BaseMap_AtlasSliceSource ("Debug/Base Map - Atlas Slice Source", Int) = 0

        [NoScaleOffset] _EmissionMap_Atlas ("Debug/Emission Map - Atlas", 2DArray) = "" {}
        _EmissionMap_AtlasSlice ("Debug/Emission Map - Atlas Slice", Int) = 0
        [NoScaleOffset] _DeformMap_Atlas ("Debug/Deform Map - Atlas", 2DArray) = "" {}
        _DeformMap_AtlasSlice ("Debug/Deform Map - Atlas Slice", Int) = 0
        [NoScaleOffset] _WeatherMap_Atlas ("Debug/Deform Map - Atlas", 2DArray) = "" {}
        _WeatherMap_AtlasSlice ("Debug/Deform Map - Atlas Slice", Int) = 0


        [Space]
        [Toggle(_DEBUG_PAWN_DATA)] _DEBUG_PAWN_DATA ("Pawn Data Debug View", Float) = 0

        [HideInInspector] _SrcBlend("__src", Float) = 1.0
        [HideInInspector] _DstBlend("__dst", Float) = 0.0
        [HideInInspector] _SrcBlendAlpha("__srcA", Float) = 1.0
        [HideInInspector] _DstBlendAlpha("__dstA", Float) = 0.0
        [HideInInspector] _ZWrite("__zw", Float) = 1.0
        [HideInInspector] _AlphaToMask("__alphaToMask", Float) = 0.0

        [HideInInspector] _Color("Legacy Color", Color) = (1.0, 1.0, 1.0, 1.0)

        [HideInInspector] _Surface("__surface", Float) = 0.0
        [HideInInspector] _Metallic("Metallic", Range(0.0, 1.0)) = 0.0
        [HideInInspector] _SpecColor("Specular", Color) = (0.2, 0.2, 0.2)

        _DayNightLightmapArray("DayNightLightmapsArray", 2DArray) = "" {}
        _DayNightLightmapArray_AtlasSlice ("DayNightLightmapsArray - Atlas Slice", Int) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline"="UniversalPipeline"
            "RenderType"="Opaque"
            "Queue"="Geometry"
        }
        LOD 100

        Blend [_SrcBlend][_DstBlend],[_SrcBlendAlpha][_DstBlendAlpha]
        ZWrite [_ZWrite]
        Cull [_Cull]
        AlphaToMask [_AlphaToMask]

        Stencil
        {
            Ref [_StencilReference]
            Comp [_StencilComparison]
            Pass [_StencilPassFront]
        }

        Pass
        {
            Name "UniversalForward"
            Tags
            {
                "LightMode" = "UniversalForwardOnly"
            }

            HLSLPROGRAM
#if (_USE_TEXTURE || USE_TEXTURE__AS_MASK)
#define USE_BASE_MAP 1
#endif

#define FRAG_NEEDS_POSITION_INPUTS 1


#pragma target 3.5

#pragma vertex vert
#pragma fragment frag

#pragma dynamic_branch _GLOBAL_ZONE_LIQUID_TYPE__WATER _GLOBAL_ZONE_LIQUID_TYPE__LAVA
#pragma dynamic_branch _ZONE_LIQUID_SHAPE__CYLINDER _ZONE_DYNAMIC_LIGHTS__CUSTOMVERTEX


#pragma shader_feature \
    _ \
    _USE_TEXTURE \
    USE_TEXTURE__AS_MASK

#pragma shader_feature \
    _UV_SOURCE__UV0 \
    _UV_SOURCE__WORLD_PLANAR_Y

#pragma shader_feature _USE_VERTEX_COLOR
#pragma shader_feature _USE_WEATHER_MAP
#pragma shader_feature _ALPHA_DETAIL_MAP
#pragma shader_feature _HALF_LAMBERT_TERM
#pragma shader_feature _WATER_EFFECT
#pragma shader_feature _HEIGHT_BASED_WATER_EFFECT
#pragma shader_feature _WATER_CAUSTICS
#pragma shader_feature _ALPHATEST_ON
#pragma shader_feature _MAINTEX_ROTATE
#pragma shader_feature _UV_WAVE_WARP

#pragma shader_feature _LIQUID_VOLUME
#pragma shader_feature _LIQUID_CONTAINER

#pragma shader_feature _GT_RIM_LIGHT
#pragma shader_feature _GT_RIM_LIGHT_FLAT
#pragma shader_feature _GT_RIM_LIGHT_USE_ALPHA

#pragma shader_feature _SPECULAR_HIGHLIGHT

#pragma shader_feature _EMISSION
#pragma shader_feature _EMISSION_USE_UV_WAVE_WARP

#pragma shader_feature _USE_DEFORM_MAP

#pragma shader_feature _USE_DAY_NIGHT_LIGHTMAP
#pragma shader_feature _USE_TEX_ARRAY_ATLAS
#pragma shader_feature _GT_BASE_MAP_ATLAS_SLICE_SOURCE__PROPERTY
#pragma shader_feature _GT_BASE_MAP_ATLAS_SLICE_SOURCE__UV1_Z

#pragma shader_feature _CRYSTAL_EFFECT

#pragma shader_feature _EYECOMP
#pragma shader_feature _MOUTHCOMP

#pragma shader_feature _ALPHA_BLUE_LIVE_ON
#pragma shader_feature _GRID_EFFECT

#pragma shader_feature _REFLECTIONS
#pragma shader_feature _REFLECTIONS_BOX_PROJECT
#pragma shader_feature _REFLECTIONS_MATCAP
#pragma shader_feature _REFLECTIONS_MATCAP_PERSP_AWARE
#pragma shader_feature _REFLECTIONS_ALBEDO_TINT
#pragma shader_feature _REFLECTIONS_USE_NORMAL_TEX

#pragma shader_feature _VERTEX_ROTATE

#pragma shader_feature _VERTEX_ANIM_FLAP
#pragma shader_feature _VERTEX_ANIM_WAVE
#pragma shader_feature _VERTEX_ANIM_WAVE_DEBUG


#pragma shader_feature _GRADIENT_MAP_ON

#pragma shader_feature _PARALLAX
#pragma shader_feature _PARALLAX_AA
#pragma shader_feature _PARALLAX_PLANAR

#pragma shader_feature _MASK_MAP_ON
#pragma shader_feature _FX_LAVA_LAMP

#pragma shader_feature _INNER_GLOW
#pragma shader_feature _STEALTH_EFFECT

#pragma shader_feature _UV_SHIFT
#pragma shader_feature _TEXEL_SNAP_UVS

#pragma shader_feature _UNITY_EDIT_MODE
#pragma shader_feature _GT_EDITOR_TIME

#pragma shader_feature _DEBUG_PAWN_DATA

#pragma dynamic_branch _COLOR_GRADE_PROTANOMALY
#pragma dynamic_branch _COLOR_GRADE_PROTANOPIA
#pragma dynamic_branch _COLOR_GRADE_DEUTERANOMALY
#pragma dynamic_branch _COLOR_GRADE_DEUTERANOPIA
#pragma dynamic_branch _COLOR_GRADE_TRITANOMALY
#pragma dynamic_branch _COLOR_GRADE_TRITANOPIA
#pragma dynamic_branch _COLOR_GRADE_ACHROMATOMALY
#pragma dynamic_branch _COLOR_GRADE_ACHROMATOPSIA

#pragma multi_compile _ LIGHTMAP_ON
#pragma multi_compile _ DIRLIGHTMAP_COMBINED
#pragma shader_feature _ UNITY_LIGHTMAP_RGBM_ENCODING UNITY_LIGHTMAP_DLDR_ENCODING

#pragma multi_compile_instancing
#pragma multi_compile _ _FORWARD_PLUS
#pragma dynamic_branch _ _ADDITIONAL_LIGHTS
#pragma dynamic_branch _ _LIGHT_LAYERS
#pragma dynamic_branch _ _MAIN_LIGHT_SHADOWS
#pragma dynamic_branch _ _MAIN_LIGHT_SHADOWS_CASCADE
#pragma dynamic_branch _ _MAIN_LIGHT_SHADOWS_SCREEN
#pragma dynamic_branch _ _ADDITIONAL_LIGHT_SHADOWS

#if __RESHARPER__
    #define LIGHTMAP_ON 1
    #define _USE_DAY_NIGHT_LIGHTMAP 1
    #define _USE_TEXTURE 1
    #define USE_TEXTURE__AS_MASK 0
    #define _UV_WAVE_WARP 0
    #define _USE_WEATHER_MAP 1
    #define _EMISSION 1
    #define _EMISSION_USE_UV_WAVE_WARP 1
    #define _GT_RIM_LIGHT 1
    #define _WATER_EFFECT 1
    #define _WATER_CAUSTICS 1
    #define _HEIGHT_BASED_WATER_EFFECT 1
    #define _ZONE_LIQUID_SHAPE__CYLINDER 1
    #define _GLOBAL_ZONE_LIQUID_TYPE__LAVA 0
    #define _USE_TEX_ARRAY_ATLAS 1
    #define _GT_BASE_MAP_ATLAS_SLICE_SOURCE__UV1_Z 1
    #define _LIQUID_CONTAINER 1
    #define _USE_DEFORM_MAP 1
    #define _USE_DAY_NIGHT_LIGHTMAP 1
    #define DIRLIGHTMAP_COMBINED 1
    #define _UNITY_EDIT_MODE 0
    #define _EYECOMP 1
#endif


#define _MAIN_LIGHT_SHADOWS_CASCADE 1
#define _ADDITIONAL_LIGHT_SHADOWS 1
#define _SHADOWS_SOFT 1
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#undef _MAIN_LIGHT_SHADOWS_CASCADE
#undef _ADDITIONAL_LIGHT_SHADOWS
#undef _SHADOWS_SOFT

DECLARE_ATLASABLE_TEX2D(_BaseMap);
DECLARE_ATLASABLE_SAMPLER(sampler_BaseMap);

#if _MASK_MAP_ON
    TEXTURE2D(_MaskMap);
    SAMPLER(sampler_MaskMap);
#endif

#if _GRADIENT_MAP_ON
    TEXTURE2D(_GradientMap);
    SAMPLER(sampler_GradientMap);
#endif

#if _USE_WEATHER_MAP
    DECLARE_ATLASABLE_TEX2D(_WeatherMap);
    DECLARE_ATLASABLE_SAMPLER(sampler_WeatherMap);
#endif

#if _EMISSION || _CRYSTAL_EFFECT
    DECLARE_ATLASABLE_TEX2D(_EmissionMap);
    DECLARE_ATLASABLE_SAMPLER(sampler_EmissionMap);
#endif

#if _USE_DEFORM_MAP
    DECLARE_ATLASABLE_TEX2D(_DeformMap);
#endif

#define _NEED_WORLD_UV (_ALPHA_DETAIL_MAP && (_USE_TEXTURE || USE_TEXTURE__AS_MASK))
#define _NEED_POSITION_VS (_WATER_EFFECT || _STEALTH_EFFECT || _ALPHA_BLUE_LIVE_ON)
#define _NEED_POSITION_0S (_LIQUID_VOLUME || _INNER_GLOW || _VERTEX_ANIM_WAVE_DEBUG)
#define _NEED_VIEW_DIR_WS (_WATER_EFFECT || _STEALTH_EFFECT)


#if _REFLECTIONS
    TEXTURE2D(_ReflectTex);
    SAMPLER(sampler_ReflectTex);

    #if _REFLECTIONS_USE_NORMAL_TEX
        TEXTURE2D(_ReflectNormalTex);
        SAMPLER(sampler_ReflectNormalTex);
    #endif

#endif

#if _PARALLAX
    TEXTURE2D(_DepthMap);
    SAMPLER(sampler_DepthMap);
#endif



float _GPhysLightmapBoost;
#if (LIGHTMAP_ON && _USE_DAY_NIGHT_LIGHTMAP)
    float _GlobalDayNightLerpValue;
#endif

#if (LIGHTMAP_ON && DIRLIGHTMAP_COMBINED)
    SAMPLER(samplerunity_LightmapInd);
 #endif

#if _USE_WEATHER_MAP
    half _ZoneWeatherMapDissolveProgress;
#endif

float _ZoneGroundFogHeight;
float _ZoneGroundFogHeightFade;
float _ZoneGroundFogDepthFadeSq;
half4 _ZoneGroundFogColor;

#define MAX_GAME_VERTEX_LIGHTS 50
float3 _GT_GameLight_Ambient_Color;
float _GT_DesaturateAndTint_TintAmount;
float3 _GT_DesaturateAndTint_TintColor;

struct GameLight
{
    float4 position;
    float4 color;
    float4 direction;
};
StructuredBuffer<GameLight> _GT_GameLight_Lights;


#if _WATER_EFFECT
    float4 _GlobalMainWaterSurfacePlane;
    half4 _GlobalWaterTintColor;
    half4 _GlobalUnderwaterFogColor;
    float2 _GlobalUnderwaterFogParams;
    float2 _GlobalUnderwaterEffectsDistanceToSurfaceFade;
    half4 _ZoneLiquidLightColor;
    half _ZoneLiquidLightAttenuation;

    float _GlobalZoneLiquidUVScale;
    float2 _GlobalUnderwaterCausticsParams;
    TEXTURE2D(_GlobalUnderwaterCausticsTex);
    SAMPLER(sampler_GlobalUnderwaterCausticsTex);
    TEXTURE2D(_GlobalLiquidResidueTex);
    SAMPLER(sampler_GlobalLiquidResidueTex);
    #if _HEIGHT_BASED_WATER_EFFECT
        float4 _ZoneLiquidPosRadiusSq;
    #endif
#endif

#if _EYECOMP
    float2 eyeTile;
    float2 eyeOffset;
    float4 EyeTexture_ST;
    float overrideUV;
    float4 overrideUVTransform;
#endif

#if _MOUTHCOMP
    TEXTURE2D(_MouthMap);
    SAMPLER(sampler_MouthMap);
#endif

struct Attributes
{
    float3 positionOS : POSITION;

    #if (_USE_TEXTURE || USE_TEXTURE__AS_MASK || _USE_WEATHER_MAP || _EMISSION || _USE_DEFORM_MAP || _REFLECTIONS)
        #if _GT_BASE_MAP_ATLAS_SLICE_SOURCE__UV1_Z
            float4 uv : TEXCOORD0;
        #else
            float2 uv : TEXCOORD0;
        #endif
    #endif

    #if (_USE_VERTEX_COLOR || _USE_DEFORM_MAP || _VERTEX_ANIM_FLAP || _VERTEX_ANIM_WAVE)
        half4 vertexColor : COLOR;
    #endif

    #if LIGHTMAP_ON
        float2 lightmapUV : TEXCOORD1;
    #endif

    #if FRAG_NEEDS_POSITION_INPUTS || _PARALLAX || _PARALLAX_PLANAR
        float3 normalOS : NORMAL;
    #endif

        float4 tangent : TANGENT;

    #if _MOUTHCOMP
        float2 mouthUV : TEXCOORD2;
    #endif

    UNITY_VERTEX_INPUT_INSTANCE_ID
};


struct Varyings
{
    float4 positionCS : SV_POSITION;
#if _NEED_POSITION_VS
    float4 positionVS : TEXCOORD12;
#endif

#if _NEED_VIEW_DIR_WS
    float3 viewDirWS : TEXCOORD16;
#endif

    #if (_USE_TEXTURE || USE_TEXTURE__AS_MASK || _EMISSION || _REFLECTIONS)
        float2 uv : TEXCOORD0;

        #if _GT_BASE_MAP_ATLAS_SLICE_SOURCE__UV1_Z
            uint baseMapSlice : TEXCOORD17;
        #endif
    #endif

    #if _NEED_WORLD_UV
        float2 worldUV : TEXCOORD13;
    #endif

    #if _INNER_GLOW
        float4 glowMask : TEXCOORD14;
    #endif


    #if (_USE_VERTEX_COLOR || _VERTEX_ANIM_FLAP || _VERTEX_ANIM_WAVE)
        half4 vertexColor : COLOR;
    #endif

    #if LIGHTMAP_ON
        float2 lightmapUV : TEXCOORD1;
    #endif

    #if FRAG_NEEDS_POSITION_INPUTS || _PARALLAX || _PARALLAX_PLANAR
        float3 normalWS : NORMAL;
        float3 positionWS : TEXCOORD3;
    #endif

    #if _NEED_POSITION_0S
            float3 positionOS : TEXCOORD26;
    #endif

    #if _PARALLAX || _PARALLAX_PLANAR
        float4 tSpace0 : TEXCOORD9;
        float4 tSpace1 : TEXCOORD10;
        float4 tSpace2 : TEXCOORD11;
    #endif

    #if _WATER_EFFECT
        float4 causticsUVs : TEXCOORD4;
        float groundToWaterPlaneSignedDistance : TEXCOORD8;
    #endif

    #if _EMISSION || _CRYSTAL_EFFECT
        float2 emissionUV : TEXCOORD5;
    #endif

    #if _LIQUID_VOLUME
        float4 liquidEdge : TEXCOORD6;
    #endif

    #if _REFLECTIONS && _REFLECTIONS_MATCAP
        float2 matcapUV : TEXCOORD7;
    #endif

    #if _MOUTHCOMP
        float2 mouthUV : TEXCOORD2;
    #endif

    float4 lightColor : TEXCOORD15;

    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

struct GTVertexLight
{
    half3 direction;
    half3 color;
    float distanceAttenuation;
    half shadowAttenuation;
    uint layerMask;
};


float GTVertexDistanceAttenuation(float distanceSqr, half2 distanceAttenuation)
{
    float lightAtten = rcp(distanceSqr);
    float2 distanceAttenuationFloat = float2(distanceAttenuation);

    half factor = half(distanceSqr * distanceAttenuationFloat.x);
    half smoothFactor = saturate(half(1.0) - factor * factor);
    smoothFactor = smoothFactor * smoothFactor;

    return lightAtten * smoothFactor;
}

half GTVertexAngleAttenuation(half3 spotDirection, half3 lightDirection, half2 spotAttenuation)
{

    half SdotL = dot(spotDirection, lightDirection);
    half atten = saturate(SdotL * spotAttenuation.x + spotAttenuation.y);
    return atten * atten;
}

GTVertexLight GetGameLight(int perObjectLightIndex, float3 positionWS)
{

    GameLight gameLight = _GT_GameLight_Lights[perObjectLightIndex];
    float4 lightPositionWS = gameLight.position;
    half3 color = gameLight.color.rgb;
    half4 distanceAndSpotAttenuation = half4(0.03f, 1.0f, 0.0f, 0.0f);



    float3 lightVector = lightPositionWS.xyz - positionWS * lightPositionWS.w;
    float distanceSqr = max(dot(lightVector, lightVector), HALF_MIN);

    half3 lightDirection = half3(lightVector * rsqrt(distanceSqr));
    float attenuation = GTVertexDistanceAttenuation(distanceSqr, distanceAndSpotAttenuation.xy);

    GTVertexLight light;
    light.direction = lightDirection;
    light.distanceAttenuation = attenuation;
    light.shadowAttenuation = 1.0;
    light.color = color;

    return light;
}


Varyings vert(Attributes input)
{
    Varyings output = (Varyings)0;

    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

    float3 posOS = input.positionOS;
    float3 normalOS = input.normalOS;

    posOS += _ZFightOffset? sign(normalOS) * abs(posOS * 0.0000002) : 0.0;

    #if _VERTEX_ROTATE
        float vr_anim = _VertexRotateAngles.w ? _Time.y : 1;
        float3 vr_rads = _VertexRotateAngles.xyz * PI / 180.0;

        posOS = RotateByEuler(posOS, vr_rads * vr_anim );
        normalOS = RotateByEuler(normalOS, vr_rads * vr_anim );
    #endif

    #if _NEED_POSITION_0S
        output.positionOS = posOS;
    #endif

    VertexPositionInputs positionInputs = GetVertexPositionInputs(posOS);
    float3 posWS = positionInputs.positionWS;

#if _NEED_VIEW_DIR_WS
    output.viewDirWS = GetWorldSpaceNormalizeViewDir(posWS);
#endif

#if _NEED_POSITION_VS
    output.positionVS = ComputeScreenPos(positionInputs.positionCS);
#endif
    float3 normalWS = TransformObjectToWorldNormal(input.normalOS);

    #if _NEED_WORLD_UV
        output.worldUV = CalcWorldSpaceUV(posWS, normalWS);
    #endif



    #if _USE_DEFORM_MAP
        float2 deformMapUVs = input.uv * _DeformMapUV0Influence;
        deformMapUVs.x += (
            dot(posOS, _DeformMapObjectSpaceOffsetsU)
        );
        deformMapUVs.y += (
            dot(posOS, _DeformMapObjectSpaceOffsetsV)
        );
        float3 objWorldPivotPosition = unity_ObjectToWorld._m03_m13_m23;
        deformMapUVs.x += DistanceSq(objWorldPivotPosition);
        deformMapUVs += _DeformMapScrollSpeed * float2(_Time.y, _Time.y);

        float3 deformMapRelativePos = SAMPLE_ATLASABLE_TEX2D_LOD(_DeformMap, sampler_linear_repeat, deformMapUVs, 0.0).rgb;
        deformMapRelativePos *= _DeformMapIntensity;
        deformMapRelativePos *= lerp(1.0, input.vertexColor.r, _DeformMapMaskByVertColorRAmount);
        posOS += deformMapRelativePos;

        float sinTimeRotAngle = dot(_SinTime, _RotateOnYAxisBySinTime);
        float cosTheta = cos(sinTimeRotAngle);
        float sinTheta = sin(sinTimeRotAngle);
        posOS = float3(
            posOS.x * cosTheta - posOS.z * sinTheta,
            posOS.y,
            posOS.x * sinTheta + posOS.z * cosTheta
        );
        posOS.xz = mul(posOS.xz, float2x2( cosTheta , -sinTheta , sinTheta , cosTheta ));
        posWS = TransformObjectToWorld(posOS);
    #endif

    #if _VERTEX_ANIM_FLAP
        float vfSide = 1.;

        if (_VertexFlapAxis.x == 1) vfSide = sign(posOS.z);
        if (_VertexFlapAxis.y == 1) vfSide = sign(posOS.x);
        if (_VertexFlapAxis.z == 1) vfSide = sign(posOS.y);

        if(length(input.vertexColor.xyz) != 0)
        {
            float vfSin = sin(_Time.y * _VertexFlapSpeed + _VertexFlapPhaseOffset);
            float vfSinMinMax = RemapValue(vfSin, float2(-1, 1), _VertexFlapDegreesMinMax);

            float vfDegrees = vfSide * vfSinMinMax;
            float3 vfPosOS = RotateAboutAxis(posOS, _VertexFlapAxis, vfDegrees);
            posWS = TransformObjectToWorld(vfPosOS);
        }
    #endif

    #if _VERTEX_ANIM_WAVE
        float3 vw_pos = posOS;
        float vw_time = _Time.y + _VertexWavePhaseOffset;

        float vw_speed = _VertexWaveParams.x;
        float vw_yaw = _VertexWaveParams.y * 100;
        float vw_roll = _VertexWaveParams.z * 100;
        float vw_scale = _VertexWaveParams.w / 100;

        float vw_new_pos;
        float vw_mask = VertexWaveMask(vw_pos, _VertexWaveEnd.xyz, _VertexWaveSphereMask, _VertexWaveEnd.w, vw_new_pos, _VertexWaveFalloff.z, _VertexWaveFalloff.xy);

        float vw_offset_ws = _VertexWaveFalloff.w ? length(posWS) : 0;

        float vw_offset_a = sin(vw_time * vw_speed + (-vw_new_pos) * vw_yaw  + vw_offset_ws) * vw_scale * vw_mask;
        float vw_offset_b = cos(vw_time * vw_speed + (-vw_new_pos) * vw_roll + vw_offset_ws) * vw_scale * vw_mask;

        if      (_VertexWaveAxes.x == 0) vw_pos.x += vw_offset_a;
        else if (_VertexWaveAxes.x == 1) vw_pos.y += vw_offset_a;
        else if (_VertexWaveAxes.x == 2) vw_pos.z += vw_offset_a;

        if      (_VertexWaveAxes.y == 0) vw_pos.x += vw_offset_b;
        else if (_VertexWaveAxes.y == 1) vw_pos.y += vw_offset_b;
        else if (_VertexWaveAxes.y == 2) vw_pos.z += vw_offset_b;

        posWS = TransformObjectToWorld(vw_pos);
    #endif

    #if _LIQUID_VOLUME
        float3 lOrigin = mul(unity_ObjectToWorld, float4(input.positionOS, 0.0)).xyz;
        float3 worldPosOffset =  lOrigin + mul(normalize(_LiquidFillNormal), _LiquidFill);
        float3 worldPosX = RotateAboutAxis(worldPosOffset, float3(0,0,1),90);
        float3 worldPosZ = RotateAboutAxis(worldPosOffset, float3(1,0,0),90);
        float3 worldPosRotated = lOrigin + (worldPosX * _LiquidSwayX) + (worldPosZ * _LiquidSwayY);

        output.liquidEdge = float4(-worldPosRotated + _LiquidFill - 0.001, 0);
    #endif

    #if (_USE_TEXTURE || USE_TEXTURE__AS_MASK || _EMISSION)

        #if _UV_SOURCE__WORLD_PLANAR_Y
            float2 uvs = positionInputs.positionWS.xz;
        #else
            float2 uvs = input.uv;
        #endif

        #if _MAINTEX_ROTATE
            uvs = RotateUV_Degrees(uvs, float2(0.5, 0.5), _RotateAngle, _RotateAnim);
        #endif

        #if _UV_WAVE_WARP
            uvs = WaveWarpUV(uvs, _WaveAmplitude, _WaveFrequency, _WaveScale);
        #endif

        #if _UV_SHIFT
            half2 _uvStep = _UvShiftSteps <= 0 ? 1. : 1. / _UvShiftSteps;
            half2 _uvShift = fmod(floor(_Time.y * _UvShiftRate) * _uvStep, 1.);
            half2 _uvOff = _uvStep + (_UvShiftOffset + _UvShiftSteps - 1) * _uvStep;
            uvs += _uvShift + _uvOff;
        #endif

        output.uv = TRANSFORM_TEX(uvs.xy, _BaseMap);

        #if _GT_BASE_MAP_ATLAS_SLICE_SOURCE__UV1_Z
            output.baseMapSlice = input.uv.z;
        #endif

        #if _EYECOMP
            float2 overrideUV = input.uv * _BaseMap_ST.xy + _EyeOverrideUVTransform.zw;
            output.uv = (output.uv * (1.0f - _EyeOverrideUV)) + (overrideUV * _EyeOverrideUV);
        #endif

        #if _EMISSION
            float2 emiUV = (uvs * _EmissionUVScrollSpeed.z)  + _EmissionUVScrollSpeed.xy * _Time.y;
            emiUV = TileAndOffset(emiUV, _BaseMap_ST.xy, _BaseMap_ST.zw);
            #if _EMISSION_USE_UV_WAVE_WARP
                emiUV = WaveWarpUV(emiUV, _WaveAmplitude, _WaveFrequency, _WaveScale);
            #endif
            output.emissionUV = emiUV;
        #endif

    #endif

    #if _USE_VERTEX_COLOR || _VERTEX_ANIM_FLAP || _VERTEX_ANIM_WAVE
        output.vertexColor = input.vertexColor;
    #endif

    #if LIGHTMAP_ON
        output.lightmapUV = input.lightmapUV * unity_LightmapST.xy + unity_LightmapST.zw;
    #endif

    #if _WATER_EFFECT
        #if _WATER_CAUSTICS
            output.causticsUVs.xy = (
                _GlobalUnderwaterCausticsParams.y
                * (positionInputs.positionWS.xz + sin(positionInputs.positionWS.xz + _Time.y * 0.5))
            );
            output.causticsUVs.zw = output.causticsUVs.xy;

            float extraOffset = _Time.y * _GlobalUnderwaterCausticsParams.x;
            output.causticsUVs.x += extraOffset;
            output.causticsUVs.w += extraOffset;
        #endif

        output.groundToWaterPlaneSignedDistance = (
            dot(posWS, _GlobalMainWaterSurfacePlane.xyz)
            + _GlobalMainWaterSurfacePlane.w
        );
    #endif

    #if _REFLECTIONS && _REFLECTIONS_MATCAP

        #if _REFLECTIONS_MATCAP_PERSP_AWARE
            float3 mcViewDir = normalize(posWS - _WorldSpaceCameraPos.xyz);
            float3 mcUp = mul((float3x3) UNITY_MATRIX_I_V, float3(0, 1, 0));
            float3 mcRt = normalize(cross(mcUp, mcViewDir));
            mcUp = cross(mcViewDir, mcRt);
            float3x3 mcRot = float3x3(mcRt, mcUp, mcViewDir);

            float2 _mcUV = mul(mcRot, normalWS).xy;
        #else
            float3 mcViewDir = mul((float3x3)UNITY_MATRIX_V, normalWS);
            float2 _mcUV = mcViewDir.xy;
        #endif

        output.matcapUV = _mcUV  * 0.5 + 0.5;
    #endif

    #if _MOUTHCOMP
        output.mouthUV = TRANSFORM_TEX(input.mouthUV, _MouthMap);
    #endif

    output.positionWS = posWS;
    output.positionCS = TransformWorldToHClip(posWS);
    output.normalWS = normalWS;

    #if _PARALLAX || _PARALLAX_PLANAR
        VertexNormalInputs normalInputs = GetVertexNormalInputs(input.normalOS, input.tangent);

        output.tSpace0 = float4(normalInputs.normalWS, output.positionWS.x);
        output.tSpace1 = float4(normalInputs.tangentWS, output.positionWS.y);
        output.tSpace2 = float4(normalInputs.bitangentWS, output.positionWS.z);
    #endif

    #if _INNER_GLOW
        float ig = 1 - saturate( length(input.positionOS + _InnerGlowParams.xyz) - _InnerGlowParams.w );
        ig = ig * ig;

        float ig_period = TWO_PI / _InnerGlowSinePeriod;
        float ig_time = _GT_Time - _InnerGlowSinePhaseShift;
        float ig_percent = saturate(ig_time / _InnerGlowSinePeriod);

        float ig_tap_mask = pulse(12., ig_percent);
        float ig_sine = sin(ig_time * ig_period + THREE_HALFS_PI) * 0.5 + 0.5;

        output.glowMask.rgb = _InnerGlowTap
            ? ig * ig_tap_mask
            : ig * (_InnerGlowSine ? ig_sine : 1);

    #endif

    UNITY_BRANCH
    if (_ZONE_DYNAMIC_LIGHTS__CUSTOMVERTEX)
    {
        float3 lightColor = _GT_GameLight_Ambient_Color;
        for (int i = 0; i < MAX_GAME_VERTEX_LIGHTS; ++i)
        {
            GTVertexLight additionalLight = GetGameLight(i, output.positionWS);
            float attenuation = saturate(additionalLight.distanceAttenuation);
            lightColor += saturate(dot(output.normalWS, additionalLight.direction)) * additionalLight.color * attenuation;
        }

        output.lightColor = float4(clamp(lightColor, 0.0, 2.0), 1.0);
    }
        return output;
}



float3 GPhysAdditionalLight(uint index, float3 worldPosition, float3 normal, half shadowFade)
{
#if !USE_FORWARD_PLUS
    index = GetPerObjectLightIndex(index);
#endif
#if USE_STRUCTURED_BUFFER_FOR_LIGHT_DATA
    float4 position = _AdditionalLightsBuffer[index].position;
    float4 attenuation = _AdditionalLightsBuffer[index].attenuation;
    half3 color = _AdditionalLightsBuffer[index].color.rgb;
    uint layers = _AdditionalLightsBuffer[index].layerMask;
#else
    float4 position = _AdditionalLightsPosition[index];
    float4 attenuation = _AdditionalLightsAttenuation[index];
    half3 color = _AdditionalLightsColor[index].rgb;
    uint layers = asuint(_AdditionalLightsLayerMasks[index]);
#endif
    if (_LIGHT_LAYERS && !IsMatchingLightLayer(layers, GetMeshRenderingLayer())) return 0;
    float3 delta = position.xyz - worldPosition * position.w;
    float distanceSquared = max(dot(delta, delta), .0001);
    float3 direction = delta * rsqrt(distanceSquared);
    float diffuse = saturate(dot(normal, direction));
    if (diffuse <= 0) return 0;
    if (position.w == 0.0) return color * diffuse;

    float falloff = saturate(1.0 - distanceSquared * attenuation.x);
    if (falloff <= 0) return 0;
    float cone = smoothstep(0.0, 1.0, dot(direction,
#if USE_STRUCTURED_BUFFER_FOR_LIGHT_DATA
        _AdditionalLightsBuffer[index].spotDirection.xyz
#else
        _AdditionalLightsSpotDir[index].xyz
#endif
        ) * attenuation.z + attenuation.w);
    if (cone <= 0) return 0;

    half shadow = 1;
    UNITY_BRANCH
    if (_ADDITIONAL_LIGHT_SHADOWS)
        shadow = lerp(AdditionalLightRealtimeShadow((int)index, worldPosition, direction), 1.0, shadowFade);
    return color * (cone * diffuse * falloff * falloff * shadow / (1.0 + distanceSquared));
}

float3 GPhysRealtimeLighting(float3 worldPosition, float3 normal, float4 clipPosition)
{
    normal = normalize(normal);
    float3 illumination = 0;
    Light sun = GetMainLight();
    if (!_LIGHT_LAYERS || IsMatchingLightLayer(sun.layerMask, GetMeshRenderingLayer()))
    {
        float diffuse = saturate(dot(normal, sun.direction)) * sun.distanceAttenuation;
        if (diffuse > 0)
        {
            UNITY_BRANCH
            if (_MAIN_LIGHT_SHADOWS_SCREEN)
                diffuse *= SampleScreenSpaceShadowmap(ComputeScreenPos(TransformWorldToHClip(worldPosition)));
            else if (_MAIN_LIGHT_SHADOWS || _MAIN_LIGHT_SHADOWS_CASCADE)
            {
                uint cascade = _MAIN_LIGHT_SHADOWS_CASCADE ? (uint)ComputeCascadeIndex(worldPosition) : 0;
                float4 shadowCoord = mul(_MainLightWorldToShadow[cascade], float4(worldPosition, 1.0));
                diffuse *= lerp(MainLightRealtimeShadow(shadowCoord), 1.0, GetMainLightShadowFade(worldPosition));
            }
            illumination += sun.color * diffuse;
        }
    }
    UNITY_BRANCH
    if (_ADDITIONAL_LIGHTS || USE_FORWARD_PLUS)
    {
    InputData inputData = (InputData)0;
    inputData.positionWS = worldPosition;
    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(clipPosition);
    half shadowFade = GetAdditionalLightShadowFade(worldPosition);
    #if USE_FORWARD_PLUS
        UNITY_LOOP for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); ++lightIndex)
        {
            FORWARD_PLUS_SUBTRACTIVE_LIGHT_CHECK
            illumination += GPhysAdditionalLight(lightIndex, worldPosition, normal, shadowFade);
        }
    #endif
    uint pixelLightCount = GetAdditionalLightsCount();
    LIGHT_LOOP_BEGIN(pixelLightCount)
        illumination += GPhysAdditionalLight(lightIndex, worldPosition, normal, shadowFade);
    LIGHT_LOOP_END
    }
    return illumination;
}

half4 frag(Varyings input, bool facing: SV_IsFrontFace) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

    half4 color = _BaseColor;

    #if (_USE_TEXTURE || USE_TEXTURE__AS_MASK)

        #if _TEXEL_SNAP_UVS
            float4 texel_size = _BaseMap_WH;

            texel_size.xy *= _TexelSnap_Factor;
            texel_size.zw /= _TexelSnap_Factor;

            float2 dST = GetFragmentDelta(input.uv, texel_size);
            input.positionWS = TexelSnap(input.positionWS, dST);
            input.normalWS = TexelSnap(input.normalWS, dST);
        #endif

        float2 texUV = input.uv.xy;

        #if _PARALLAX || _PARALLAX_PLANAR
            float3 _wv = GetWorldSpaceViewDir(input.positionWS);

            float3 _wn = input.tSpace0.xyz;
            float3 _wt = input.tSpace1.xyz;
            float3 _wbt = input.tSpace2.xyz;

            float3 t2w0 = float3(_wt.x, _wbt.x, _wn.x);
            float3 t2w1 = float3(_wt.y, _wbt.y, _wn.y);
            float3 t2w2 = float3(_wt.z, _wbt.z, _wn.z);

            float3 tanViewDir =
                t2w0 * _wv.x +
                t2w1 * _wv.y +
                t2w2 * _wv.z ;
        #endif

        #if _PARALLAX
            float nDotV = saturate( dot(input.normalWS, _wv) );
            int numSteps = (int) lerp(_ParallaxSamplesMinMax.y, _ParallaxSamplesMinMax.x, nDotV );

            texUV = GetParallaxUVs(input.uv, tanViewDir, numSteps, _ParallaxAmplitude, TEXTURE2D_ARGS(_DepthMap, sampler_DepthMap));

            #if _PARALLAX_AA
                texUV = GetAntiAliasUV(texUV, _BaseMap_WH, (_ParallaxAABias / 255.0) * 0.9999);
            #endif

        #elif _PARALLAX_PLANAR
            texUV = ToPlanarParallaxUVs(input.uv, tanViewDir, _ParallaxAmplitude);
        #endif

        #if _USE_TEX_ARRAY_ATLAS && _GT_BASE_MAP_ATLAS_SLICE_SOURCE__UV1_Z
            _BaseMap_AtlasSlice = input.baseMapSlice;
        #endif

        half4 textureSample = SAMPLE_ATLASABLE_TEX2D(_BaseMap, sampler_BaseMap, texUV, _TexMipBias);

        #if USE_TEXTURE__AS_MASK
            color = (
                _BaseColor * textureSample.r
                + _GChannelColor * textureSample.g
                + _BChannelColor * textureSample.b
                + _AChannelColor * textureSample.a
            );
        #else
            color *= textureSample;
        #endif

        #if _ALPHA_DETAIL_MAP
            half2 detailInUV = _AlphaDetail_WorldSpace == 1.0f ? QuantizeUV(input.worldUV, _BaseMap_WH.zw, 2.5) : texUV;
            half2 detailUV = TileAndOffset(detailInUV, _AlphaDetail_ST.xy, _AlphaDetail_ST.zw);

            detailUV = FilterNiceUV(detailUV, _BaseMap_WH.zw);
            half4 detailSample = SAMPLE_ATLASABLE_TEX2D(_BaseMap, sampler_BaseMap, detailUV, _TexMipBias);
            color.rgb = Blend_Overlay(color.rgb, detailSample.a, _AlphaDetail_Opacity);
        #endif

    #endif

    #if (_USE_WEATHER_MAP)
        half4 weatherMapSample = SAMPLE_ATLASABLE_TEX2D(_WeatherMap, sampler_WeatherMap, input.uv.xy, _TexMipBias);
        const half weatherMapDissolveMask = saturate(
            Progress(weatherMapSample.a, _WeatherMapDissolveEdgeSize, _ZoneWeatherMapDissolveProgress)
        );
        color = lerp(weatherMapSample, color, weatherMapDissolveMask);
    #endif

    #if _EYECOMP
        half4 faceTextureSample = SAMPLE_ATLASABLE_TEX2D(_BaseMap, sampler_BaseMap, input.uv.xy, _TexMipBias);
        EyeTexture_ST.x = _EyeTileOffsetUV.x;
        EyeTexture_ST.y = _EyeTileOffsetUV.y;
        EyeTexture_ST.z = _EyeTileOffsetUV.z;
        EyeTexture_ST.w = _EyeTileOffsetUV.w;
        half4 eyeTextureSample = SAMPLE_ATLASABLE_TEX2D(_BaseMap, sampler_BaseMap, (input.uv.xy * EyeTexture_ST.xy)+EyeTexture_ST.zw, _TexMipBias);
        color = (eyeTextureSample.b*(1-faceTextureSample.a)) + (faceTextureSample.r*faceTextureSample.a);
        color.a = 1;
    #endif

    #if _MOUTHCOMP
        half4 mouthTextureSample = SAMPLE_TEXTURE2D(_MouthMap, sampler_MouthMap, input.mouthUV);
        color = (mouthTextureSample * mouthTextureSample.a) + (color * (1-mouthTextureSample.a));
    #endif

    #if _USE_VERTEX_COLOR
        color *= input.vertexColor;
    #endif

    float3 realtimeLight = GPhysRealtimeLighting(input.positionWS, input.normalWS, input.positionCS);
    #ifdef LIGHTMAP_ON
    
        #if _USE_DAY_NIGHT_LIGHTMAP && DIRLIGHTMAP_COMBINED && !_UNITY_EDIT_MODE
            float4 lightmapColor = lerp(
                SAMPLE_TEXTURE2D(unity_Lightmap, samplerunity_Lightmap, input.lightmapUV),
                SAMPLE_TEXTURE2D(unity_LightmapInd, samplerunity_LightmapInd, input.lightmapUV),
                _GlobalDayNightLerpValue);
        #else
            float4 lightmapColor = SAMPLE_TEXTURE2D(unity_Lightmap, samplerunity_Lightmap, input.lightmapUV);
        #endif
    
        color.rgb *= UnpackLightmap(lightmapColor);
    #endif

    color.rgb *= 1.0 + realtimeLight;


    #if _CRYSTAL_EFFECT
        float3 wvDir = GetWorldSpaceViewDir(input.positionWS);
        float3 crsAvg = (float3(0, -1, 1) + wvDir) * 0.5;
        float3 crsDir = 1 - dot(input.normalWS, crsAvg);
        crsDir *= crsDir *= crsDir;
        float3 crsRim = saturate(pow(crsDir, _CrystalPower));
        color.rgb *= lerp(color.rgb, crsRim * _CrystalRimColor.rgb, _CrystalRimColor.a * 1.05);
    #endif

    #if _USE_TEXTURE && _MASK_MAP_ON && _FX_LAVA_LAMP && _GRADIENT_MAP_ON
        float2 maskUV = texUV.xy * _MaskMap_ST.xy + _MaskMap_ST.zw;

        color.rgb = LavaBlobEffect(color.rgb, 0.23, maskUV,
            TEXTURE2D_ARGS(_MaskMap, sampler_MaskMap),
            TEXTURE2D_ARGS(_GradientMap, sampler_GradientMap));
    #endif

    #if _USE_TEXTURE && _GRID_EFFECT
        float gePixel = (color.r + color.g + color.b) / 3.;
        color.rgb = GridEffect(texUV, gePixel, _BaseMap_WH.zw, _BaseColor, 0.01);
    #endif

    #if _REFLECTIONS

        #if _REFLECTIONS_MATCAP
            float2 refUV = input.matcapUV;

        #else
            float3 refDir = GetWorldSpaceViewDir(input.positionWS);
            float3 refCoords = reflect(-normalize(refDir), input.normalWS);

            #if _REFLECTIONS_BOX_PROJECT
                float3 refBoxExtents = _ReflectBoxSize * 0.5;
                float3 refBoxMin = _ReflectBoxCubePos - refBoxExtents;
                float3 refBoxMax = _ReflectBoxCubePos + refBoxExtents;

                refCoords = BoxProject(refCoords, input.positionWS, _ReflectBoxCubePos, refBoxMin, refBoxMax);
            #endif

            refCoords = RotateAroundY_Degrees(refCoords, _ReflectRotate);

            float2 refUV = ToRadialCoords( refCoords + _ReflectOffset.xyz );
            refUV = refUV * _ReflectScale.xy;
        #endif

        #if _REFLECTIONS_USE_NORMAL_TEX
            float3 refTexN = UnpackNormal(SAMPLE_TEXTURE2D(_ReflectNormalTex, sampler_ReflectNormalTex, input.uv));
            refUV = refUV + refTexN.xy;
        #endif

        half4 refTex = SAMPLE_TEXTURE2D(_ReflectTex, sampler_ReflectTex, refUV);

        #if _REFLECTIONS_ALBEDO_TINT
            half3 mcCol = refTex.rgb * color.rgb * _ReflectTint.rgb;
        #else
            half3 mcCol = refTex.rgb * _ReflectTint.rgb;
        #endif

        half refAlpha = _ReflectOpacity * color.a;
        color.rgb = lerp(color.rgb, mcCol * _ReflectExposure, refAlpha);

    #endif

    #if _HALF_LAMBERT_TERM
        float3 hl_vdir = normalize(GetWorldSpaceViewDir(input.positionWS));
        float hl_ndotl = max(0.0,dot(input.normalWS, hl_vdir));
        float hl_diff = pow(hl_ndotl * 0.5 + 0.5,2.0);
        color.rgb *= hl_diff;
    #endif

    #if _GT_RIM_LIGHT
        float3 rl_view_dir = normalize(input.positionWS - _WorldSpaceCameraPos);
        half3 rl_color = half3(0.314, 0.396, 0.533);
        half rl_spec = GetGTClassicRimLight(rl_view_dir, input.normalWS, _Smoothness);

        #if _USE_TEXTURE && _GT_RIM_LIGHT_USE_ALPHA
            rl_spec *= textureSample.a;
        #endif

        color.rgb += rl_spec * rl_color;
    #endif

    #if _SPECULAR_HIGHLIGHT
        float sh_pow = _SpecularPowerIntensity.x;
        float sh_int = _SpecularPowerIntensity.y;

        float sh_term = SpecularHighlight(TransformViewToWorldDir(normalize(_SpecularDir)), input.normalWS, GetWorldSpaceViewDir(input.positionWS), sh_pow, sh_int);
        sh_term *= _SpecularColor.a;

        half3 sh_color = _SpecularColor.rgb;

        #if _USE_TEXTURE
            sh_term *= textureSample.a;
            if (_SpecularUseDiffuseColor) sh_color = textureSample.rgb;
        #endif

        color.rgb += sh_term * sh_color;

    #endif

    #if _EMISSION || _CRYSTAL_EFFECT
        half3 emissionValue = _EmissionColor.rgb * _EmissionColor.a;

        #if _ALPHA_DETAIL_MAP
            emissionValue = Blend_Multiply(emissionValue, detailSample.a, _AlphaDetail_Opacity);
        #endif

        #if _PARALLAX
            float2 emUV = GetParallaxUVs(input.emissionUV, tanViewDir, numSteps, _ParallaxAmplitude, TEXTURE2D_ARGS(_DepthMap, sampler_DepthMap));
        #elif _PARALLAX_PLANAR
            float2 emUV = ToPlanarParallaxUVs(input.emissionUV, tanViewDir, _ParallaxAmplitude);
        #else
            float2 emUV = input.emissionUV;
        #endif

        half4 emiMap = SAMPLE_ATLASABLE_TEX2D(_EmissionMap, sampler_EmissionMap, emUV, _TexMipBias);
        const half emissionDissolveMask = saturate(
            Progress(emiMap.a, _EmissionDissolveEdgeSize, _EmissionDissolveProgress)
        );
        emissionValue *= emiMap.rgb * emissionDissolveMask * (pow(abs(sin(_Time.x * _EmissionDissolveAnimation.y)), _EmissionDissolveAnimation.x));
        half3 emissiveColor = emissionValue * lerp(1.0, color.a, _EmissionMaskByBaseMapAlpha);

        if (!_ZONE_DYNAMIC_LIGHTS__CUSTOMVERTEX) color.rgb += emissiveColor;

    #endif

    float offsetYFromCamera = input.positionWS.y - _WorldSpaceCameraPos.y;
    float inFogFraction = (_ZoneGroundFogHeight - _WorldSpaceCameraPos.y) / offsetYFromCamera;
    inFogFraction = saturate(0.5 + (inFogFraction - 0.5) * sign(offsetYFromCamera));
    float camDistSq = DistanceSq(input.positionWS, _WorldSpaceCameraPos);
    float vertDist = saturate(saturate((_ZoneGroundFogHeight - input.positionWS.y) * _ZoneGroundFogHeightFade) + saturate((_ZoneGroundFogHeight - _WorldSpaceCameraPos.y) * _ZoneGroundFogHeightFade));
    float groundFogMask = vertDist * saturate(inFogFraction * inFogFraction * camDistSq * _ZoneGroundFogDepthFadeSq);

    color = lerp(
        float4(color.rgb, saturate(color.a)),
        _ZoneGroundFogColor,
        groundFogMask * _ZoneGroundFogColor.a
    );

    #if _INNER_GLOW
        color.rgb = Blend_Screen(color.rgb, _InnerGlowColor.rgb, input.glowMask.r);
    #endif

    #if _WATER_EFFECT
        float groundToWaterPlaneSignedDistance = input.groundToWaterPlaneSignedDistance;
        UNITY_BRANCH
        if (_GLOBAL_ZONE_LIQUID_TYPE__LAVA)
        {
            half4 lavaCausticsTexSample = SAMPLE_TEXTURE2D(
                _GlobalUnderwaterCausticsTex,
                sampler_GlobalUnderwaterCausticsTex,
                input.positionWS.xz * _GlobalZoneLiquidUVScale
            );

            half shoreDistMask = 1.0 - saturate(abs(groundToWaterPlaneSignedDistance) * 2.0);
            shoreDistMask *= shoreDistMask * shoreDistMask * shoreDistMask;
            color = lerp(color, lavaCausticsTexSample, shoreDistMask * lavaCausticsTexSample.a);
            half lavaLightDirectionMask = saturate((-input.normalWS.y - 0.3));
            color += color * (1.0 - (saturate(abs(groundToWaterPlaneSignedDistance) * _ZoneLiquidLightAttenuation))) * lavaLightDirectionMask * _ZoneLiquidLightColor;
        }

        half4 waterColor = color;
        bool doWaterEffect = true;
        #if _HEIGHT_BASED_WATER_EFFECT
            doWaterEffect = groundToWaterPlaneSignedDistance < 0;
        #endif

        #if _WATER_CAUSTICS
        UNITY_BRANCH
        if (!_GLOBAL_ZONE_LIQUID_TYPE__LAVA)
        {
            half4 causticsTexSample1 = SAMPLE_TEXTURE2D(
                _GlobalUnderwaterCausticsTex, sampler_GlobalUnderwaterCausticsTex, input.causticsUVs.xy
            );
            half4 causticsTexSample2 = SAMPLE_TEXTURE2D(
                _GlobalUnderwaterCausticsTex, sampler_GlobalUnderwaterCausticsTex, input.causticsUVs.zw
            );
            half causticsNormalMultiplier = saturate(input.normalWS.y);
            half causticsContribution = (
                (causticsTexSample1.g * causticsTexSample2.a * 8.0)
                * (causticsNormalMultiplier * causticsNormalMultiplier)
            );
            waterColor = saturate(waterColor + causticsContribution);
        }
        #endif

        if(doWaterEffect) {
        float waterFogDistance = length(_WorldSpaceCameraPos - input.positionWS);
        waterFogDistance = (
            (waterFogDistance - _GlobalUnderwaterFogParams.x) / (_GlobalUnderwaterFogParams.y + 0.00024414)
        );
        waterFogDistance = waterFogDistance * waterFogDistance;

        float waterFogInfluence = saturate(
            (-groundToWaterPlaneSignedDistance - _GlobalUnderwaterEffectsDistanceToSurfaceFade.x)
            / (
                _GlobalUnderwaterEffectsDistanceToSurfaceFade.y
                - _GlobalUnderwaterEffectsDistanceToSurfaceFade.x
            )
        );

        float water_depth = input.positionVS.z / input.positionVS.w;
        water_depth = 1.0 - water_depth;

        float waterFogRemapped = min(waterFogDistance, waterFogInfluence);
        float waterFogMask = saturate(waterFogRemapped * _GlobalUnderwaterFogColor.a);

        float water_edge = 1.0 - dot(input.normalWS, input.viewDirWS);
        waterFogMask *= water_depth;

        float waterTintMask = _GlobalWaterTintColor.a;

        waterColor.rgb = lerp(waterColor.rgb, _GlobalUnderwaterFogColor.rgb, waterFogMask);
        waterColor.rgb = lerp(waterColor.rgb, _GlobalWaterTintColor.rgb, waterTintMask);

        #if 1
        {
            float zd = (input.positionVS.z) / input.positionVS.w;
            zd = 1.0 - saturate(zd / 0.0025);

            float water_term = pow(max(water_edge + water_depth, 0.0), 1.36);

            waterColor.rgb = Blend_SoftLight(waterColor.rgb, waterColor.rgb * 1.26f, zd * 0.56);

            #if _USE_TEXTURE
                waterColor.rgb = Blend_SoftLight(waterColor.rgb, bias(luma(textureSample.rgb).r, 0.5), 0.05);
            #endif
        }
        #endif

        #if _HEIGHT_BASED_WATER_EFFECT
            float underwaterMask = saturate(-groundToWaterPlaneSignedDistance * 1000.0);

            if (_ZONE_LIQUID_SHAPE__CYLINDER)
            {
                float zoneCyl_distSq = DistanceSq(
                    _ZoneLiquidPosRadiusSq.xz, input.positionWS.xz
                );
                float insideRadiusMask = saturate(
                    (_ZoneLiquidPosRadiusSq.w - zoneCyl_distSq) * 1000.0
                );

                float aboveBottomCapMask = saturate(
                    (input.positionWS.y - _ZoneLiquidPosRadiusSq.y) * 1000.0
                );

                underwaterMask *= insideRadiusMask * aboveBottomCapMask;
            }

            waterColor.rgb = lerp(color.rgb, waterColor.rgb, underwaterMask);
        #endif

        }
        color.rgb = lerp(color.rgb, waterColor.rgb, doWaterEffect);
    #endif

    #if _LIQUID_CONTAINER
        #define _LIQUID_VOLUME_ALLOW 0
    #else
        #define _LIQUID_VOLUME_ALLOW 1
    #endif

    #if _LIQUID_VOLUME && _LIQUID_VOLUME_ALLOW
        float _freq = 8;
        float _amp = 0.15;

        float swayStrength = abs(_LiquidSwayX) + abs(_LiquidSwayY);
        float sway = sin((input.liquidEdge.x * _freq) + (input.liquidEdge.z * _freq) + _Time.y) * (_amp * swayStrength);
        float liquidEdge = input.liquidEdge.y + sway;

        #if _USE_TEXTURE
            float4 surfColor = _LiquidSurfaceColor;
        #else
            float4 surfColor = _LiquidSurfaceColor * color;
        #endif

        color = facing > 0 ? color : surfColor;
    #endif

    #if _VERTEX_ANIM_WAVE_DEBUG
        float vw_new_pos;
        float vw_mask = VertexWaveMask(input.positionOS, _VertexWaveEnd.xyz, _VertexWaveSphereMask, _VertexWaveEnd.w, vw_new_pos, _VertexWaveFalloff.z, _VertexWaveFalloff.xy);
        color.rgb = lerp(frac(vw_new_pos), vw_mask, 1);
        color.rgb = input.vertexColor.rgb;
    #endif

    #if _DEBUG_PAWN_DATA
        float3 pn_posWS = input.positionWS;
        half3 pn_out_colors = 0;

        for (int j = 0; j < _GT_PawnActiveCount; ++j)
        {
            float4x4 pawn = _GT_PawnData[j];

            float4 pn_head  = pawn._m00_m01_m02_m03;
            float4 pn_body  = pawn._m10_m11_m12_m13;
            float4 pn_left  = pawn._m20_m21_m22_m23;
            float4 pn_right = pawn._m30_m31_m32_m33;

            float pn_m_head  = 1.0 - step(saturate(-(length(pn_posWS -  pn_head.xyz) -  pn_head.w)), 0);
            float pn_m_body  = 1.0 - step(saturate(-(length(pn_posWS -  pn_body.xyz) -  pn_body.w)), 0);
            float pn_m_left  = 1.0 - step(saturate(-(length(pn_posWS -  pn_left.xyz) -  pn_left.w)), 0);
            float pn_m_right = 1.0 - step(saturate(-(length(pn_posWS - pn_right.xyz) - pn_right.w)), 0);

            pn_out_colors +=
                pn_m_head  * half3(1,0,1) +
                pn_m_body  * half3(0,1,0) +
                pn_m_left  * half3(0,0,1) +
                pn_m_right * half3(1,0,0);
        }

        color.rgb += pn_out_colors;
    #endif

    if (_GreyZoneActive && !_GreyZoneException)
    {
        color.rgb = saturate(mul(_GT_CG_Achromatopsia, color.rgb));
    }

    if (_GTGameModes_PlayableBoundary_IsEnabled)
    {
        float signedDistResult = 1e20;
        float nonZeroSmoothRadius = _GTGameModes_PlayableBoundary_NonZeroSmoothRadius;

        for (int i = 0; i < 8; ++i)
        {
            float3 cyl_center = _GTGameModes_PlayableBoundary_Cylinders_Centers[i].xyz;
            float cyl_radius = _GTGameModes_PlayableBoundary_Cylinders_RadiusHeights[i].x;
            float cyl_height = _GTGameModes_PlayableBoundary_Cylinders_RadiusHeights[i].y;
            float3 pos = cyl_center - input.positionWS;
            float signedDist_of_tracked_to_cyl = length(pos.xz) - cyl_radius;
            signedDistResult = SDFSmoothMerge(signedDistResult, signedDist_of_tracked_to_cyl, nonZeroSmoothRadius);
        }

        half4 playableBoundaryOutsideColor = half4(1.0, 0.0, 1.0, 0.05);
        half4 playableBoundaryBorderColor = half4(1.0, 0.05, 0.2, 1.0);
        half borderNonZeroFeatherWidth = 2.0;
        half playableBoundaryMaxDistance = 40.0f;

        half notTooFarMask = abs(signedDistResult) < playableBoundaryMaxDistance ? 1.0f : 0.0f;
        half outsideMask = saturate(signedDistResult);
        half borderMask = saturate(1.0 - abs(signedDistResult / borderNonZeroFeatherWidth));
        borderMask *= borderMask * borderMask;

        color.rgb += notTooFarMask * (
            (outsideMask * playableBoundaryOutsideColor.xyz * playableBoundaryOutsideColor.w)
            + (borderMask * playableBoundaryBorderColor.xyz * playableBoundaryBorderColor.w)
            + ((borderMask * borderMask * borderMask * borderMask * borderMask) * 0.7)
        );
    }

    if (_COLOR_GRADE_PROTANOMALY)
        color.rgb = saturate(mul(_GT_CG_Protanomaly, color.rgb));
    else if (_COLOR_GRADE_PROTANOPIA)
        color.rgb = saturate(mul(_GT_CG_Protanopia, color.rgb));
    else if (_COLOR_GRADE_DEUTERANOMALY)
        color.rgb = saturate(mul(_GT_CG_Deuteranomaly, color.rgb));
    else if (_COLOR_GRADE_DEUTERANOPIA)
        color.rgb = saturate(mul(_GT_CG_Deuteranopia, color.rgb));
    else if (_COLOR_GRADE_TRITANOMALY)
        color.rgb = saturate(mul(_GT_CG_Tritanomaly, color.rgb));
    else if (_COLOR_GRADE_TRITANOPIA)
        color.rgb = saturate(mul(_GT_CG_Tritanopia, color.rgb));
    else if (_COLOR_GRADE_ACHROMATOMALY)
        color.rgb = saturate(mul(_GT_CG_Achromatomaly, color.rgb));
    else if (_COLOR_GRADE_ACHROMATOPSIA)
        color.rgb = saturate(mul(_GT_CG_Achromatopsia, color.rgb));

    float clip_mask = 0;

    #if _ALPHATEST_ON
        clip_mask = min(clip_mask, color.a - _Cutoff);
    #elif _ALPHA_BLUE_LIVE_ON
        float in_alpha = color.a - _Cutoff;
        float2 screen_uv = input.positionVS.xy / input.positionVS.w;
        float clip_blue = DitherBlue(screen_uv, in_alpha, 0) * 2.h - 1.h;
        clip_mask = min(clip_mask, clip_blue);
    #endif

    #if _LIQUID_CONTAINER
        float lc_mask = dot(input.positionWS.xyz - _LiquidPlanePosition, _LiquidPlaneNormal);
        clip_mask = min(clip_mask, lc_mask);
    #elif _LIQUID_VOLUME
        float3 lv_cut = -step(liquidEdge, 0.5);
        clip_mask = min(clip_mask, lv_cut);
    #endif

    #if _ALPHATEST_ON || _ALPHA_BLUE_LIVE_ON || _LIQUID_CONTAINER || _LIQUID_VOLUME
        clip(clip_mask);
    #endif

    UNITY_BRANCH
    if (_ZONE_DYNAMIC_LIGHTS__CUSTOMVERTEX)
    {
        color.rgb *= input.lightColor.rgb;
        #if _EMISSION || _CRYSTAL_EFFECT
            color.rgb += emissiveColor * _EmissionIntensityInDynamic;
        #endif
        float grayscale = dot(color.rgb, float3(0.299, 0.587, 0.114));
        float3 tint = grayscale * _GT_DesaturateAndTint_TintColor;
        color.rgb = _GT_DesaturateAndTint_TintAmount * tint + (1 - _GT_DesaturateAndTint_TintAmount) * color.rgb;
    }

    return color;
}
            ENDHLSL
        }


        Pass
        {
            Name "ShadowCaster"
            Tags
            {
                "LightMode" = "ShadowCaster"
            }

            ColorMask 0
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
#pragma target 3.5

#pragma vertex shadowVert
#pragma fragment shadowFrag

#pragma shader_feature _ALPHATEST_ON
#pragma shader_feature _USE_TEXTURE
#pragma multi_compile_instancing
#pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
#pragma shader_feature _USE_TEX_ARRAY_ATLAS
#pragma shader_feature _GT_BASE_MAP_ATLAS_SLICE_SOURCE__UV1_Z


#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

float3 _LightDirection;
float3 _LightPosition;

DECLARE_ATLASABLE_TEX2D(_BaseMap);
DECLARE_ATLASABLE_SAMPLER(sampler_BaseMap);

struct ShadowAttributes
{
    float3 positionOS : POSITION;
    float3 normalOS : NORMAL;
#if _USE_TEX_ARRAY_ATLAS && _GT_BASE_MAP_ATLAS_SLICE_SOURCE__UV1_Z
    float3 uv1 : TEXCOORD1;
#endif

    #if (_ALPHATEST_ON && _USE_TEXTURE)
        float2 uv : TEXCOORD0;
    #endif

    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct ShadowVaryings
{
    float4 positionCS : SV_POSITION;
#if _USE_TEX_ARRAY_ATLAS && _GT_BASE_MAP_ATLAS_SLICE_SOURCE__UV1_Z
    nointerpolation float atlasSlice : TEXCOORD1;
#endif

    #if (_ALPHATEST_ON && _USE_TEXTURE)
        float2 uv: TEXCOORD0;
    #endif
};

ShadowVaryings shadowVert(ShadowAttributes input)
{
    ShadowVaryings output = (ShadowVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);

    #if (_ALPHATEST_ON && _USE_TEXTURE)
        output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
    #endif

#if _USE_TEX_ARRAY_ATLAS && _GT_BASE_MAP_ATLAS_SLICE_SOURCE__UV1_Z
    output.atlasSlice = input.uv1.z;
#endif
    float3 positionWS = TransformObjectToWorld(input.positionOS);
    float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
#if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
    float3 lightDirection = normalize(_LightPosition - positionWS);
#else
    float3 lightDirection = _LightDirection;
#endif
    output.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirection)));
    return output;
}

half4 shadowFrag(ShadowVaryings input) : SV_TARGET
{
    #if (_ALPHATEST_ON  && _USE_TEXTURE)
        float alpha = _BaseColor.a;
        #if _USE_TEX_ARRAY_ATLAS && _GT_BASE_MAP_ATLAS_SLICE_SOURCE__UV1_Z
            alpha *= SAMPLE_TEXTURE2D_ARRAY(_BaseMap_Atlas, sampler_BaseMap_Atlas, input.uv, input.atlasSlice).a;
        #else
            alpha *= SAMPLE_ATLASABLE_TEX2D(_BaseMap, sampler_BaseMap, input.uv, 0.0).a;
        #endif
        clip(alpha - _Cutoff);
    #endif

    return 0;
}
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags
            {
                "LightMode" = "DepthOnly"
            }

            ColorMask 0
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
#pragma target 3.5

#pragma vertex depthVert
#pragma fragment depthFrag

#pragma shader_feature _ALPHATEST_ON
#pragma shader_feature _USE_TEXTURE
#pragma multi_compile_instancing
#pragma shader_feature _USE_TEX_ARRAY_ATLAS
#pragma shader_feature _GT_BASE_MAP_ATLAS_SLICE_SOURCE__UV1_Z



DECLARE_ATLASABLE_TEX2D(_BaseMap);
DECLARE_ATLASABLE_SAMPLER(sampler_BaseMap);

struct DepthAttributes
{
    float3 positionOS : POSITION;
#if _USE_TEX_ARRAY_ATLAS && _GT_BASE_MAP_ATLAS_SLICE_SOURCE__UV1_Z
    float3 uv1 : TEXCOORD1;
#endif

    #if (_ALPHATEST_ON && _USE_TEXTURE)
        float2 uv : TEXCOORD0;
    #endif

    UNITY_VERTEX_INPUT_INSTANCE_ID
};


struct DepthVaryings
{
    float4 positionCS : SV_POSITION;
#if _USE_TEX_ARRAY_ATLAS && _GT_BASE_MAP_ATLAS_SLICE_SOURCE__UV1_Z
    nointerpolation float atlasSlice : TEXCOORD1;
#endif

    #if (_ALPHATEST_ON && _USE_TEXTURE)
        float2 uv : TEXCOORD0;
    #endif

    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};


DepthVaryings depthVert(DepthAttributes input)
{
    DepthVaryings output = (DepthVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, output);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
#if _USE_TEX_ARRAY_ATLAS && _GT_BASE_MAP_ATLAS_SLICE_SOURCE__UV1_Z
    output.atlasSlice = input.uv1.z;
#endif

    #if (_ALPHATEST_ON && _USE_TEXTURE)
        output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
    #endif

    output.positionCS = TransformObjectToHClip(input.positionOS);
    return output;
}

half4 depthFrag(DepthVaryings input) : SV_TARGET
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

    #if (_ALPHATEST_ON  && _USE_TEXTURE)
        float alpha = _BaseColor.a;
        #if _USE_TEX_ARRAY_ATLAS && _GT_BASE_MAP_ATLAS_SLICE_SOURCE__UV1_Z
            alpha *= SAMPLE_TEXTURE2D_ARRAY(_BaseMap_Atlas, sampler_BaseMap_Atlas, input.uv, input.atlasSlice).a;
        #else
            alpha *= SAMPLE_ATLASABLE_TEX2D(_BaseMap, sampler_BaseMap, input.uv, 0.0).a;
        #endif
        clip(alpha - _Cutoff);
    #endif

    return input.positionCS.z;
}
            ENDHLSL
        }

        Pass
        {
            Name "Meta"
            Tags
            {
                "LightMode" = "Meta"
            }

            Blend [_SrcBlend][_DstBlend],[_SrcBlendAlpha][_DstBlendAlpha]
            Cull Off

            HLSLPROGRAM
#pragma target 3.0

#pragma vertex UniversalVertexMeta
#pragma fragment CustomFragmentMeta

#pragma shader_feature_local_fragment _ALPHATEST_ON
#pragma shader_feature_local_fragment _EMISSION

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/UniversalMetaPass.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/BRDF.hlsl"




DECLARE_ATLASABLE_TEX2D(_BaseMap);
DECLARE_ATLASABLE_SAMPLER(sampler_BaseMap);

#if _EMISSION
DECLARE_ATLASABLE_TEX2D(_EmissionMap);
DECLARE_ATLASABLE_SAMPLER(sampler_EmissionMap);
#endif

float4 CustomFragmentMeta(Varyings input) : SV_Target
{
    float3 metaColor;

    half4 albedo = SAMPLE_ATLASABLE_TEX2D(_BaseMap, sampler_BaseMap, input.uv, 0.0);
    half alpha = albedo.a * _BaseColor.a;

    #if _ALPHATEST_ON
    clip(alpha - _Cutoff);
    #endif

    albedo.rgb *= _BaseColor.rgb;
    BRDFData brdfData;
    InitializeBRDFData(albedo.rgb, _Metallic, half3(0.0, 0.0, 0.0), _Smoothness, alpha, brdfData);
    metaColor = brdfData.diffuse + brdfData.specular * brdfData.roughness * 0.5;

    #if _EMISSION
    float3 emissionColor = SAMPLE_ATLASABLE_TEX2D(_EmissionMap, sampler_EmissionMap, input.uv, 0.0).rgb * _EmissionColor.rgb;
    metaColor = max(metaColor, emissionColor);
    #endif

    return float4(metaColor, 1.0);
}
            ENDHLSL
        }
    }


}
