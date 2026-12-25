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

// Built-in pipeline stand-in for GPhys' Dec shader graph with Remove Gray Background and Use Vertex Blood Color on:
// keys out the splat textures' light-gray backdrop, takes brightness from the texture and hue from the vertex colour.
// No keywords, so a player build cannot strip the variant it needs.
Shader "Hidden/GibFixtureBlood"
{
    Properties
    {
        _MainTex ("Splat", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "Queue" = "Transparent+10" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 t = tex2D(_MainTex, i.uv);
                float hi = max(t.r, max(t.g, t.b)), lo = min(t.r, min(t.g, t.b));
                float key = smoothstep(.06, .28, (hi - lo) + saturate(.72 - lo) * .6) * t.a;
                float shade = lerp(.55, 1.3, saturate(t.r * 1.5));
                return fixed4(i.color.rgb * shade, key * i.color.a);
            }
            ENDCG
        }
    }
}
