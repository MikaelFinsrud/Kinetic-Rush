// Copyright (c) 2026 Cobalt Graphics. All rights reserved.
// Cobalt VFX - opaque debris for mesh particles (rocks, shards): fixed-direction lambert with ambient, tinted by the particle
// colour; the particle colour's alpha drives a hot glow (lava rocks cooling down). Built-in and URP (plain unlit pass).
Shader "Cobalt VFX/Debris"
{
    Properties
    {
        _Color ("Albedo", Color) = (0.16, 0.14, 0.13, 1)
        [HDR] _GlowColor ("Hot Glow", Color) = (3, 1.2, 0.3, 1)
        _LightDir ("Light Direction", Vector) = (0.4, 1, 0.3, 0)
        _Wrap ("Wrap Lighting", Range(0, 1)) = 0
        _MainTex ("Surface (RGB detail, A height)", 2D) = "white" {}
        _TexAmount ("Surface Amount", Range(0, 1)) = 0
        _Bump ("Surface Relief", Range(0, 3)) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Geometry" "RenderType" = "Opaque" }
        Pass
        {
            ZWrite On
            Cull Back
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            half4 _Color, _GlowColor;
            float4 _LightDir;
            half _Wrap, _TexAmount, _Bump;
            sampler2D _MainTex;
            float4 _MainTex_ST;

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float3 n : TEXCOORD0; float3 wp : TEXCOORD1; float2 uv : TEXCOORD2; half4 color : COLOR; };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.n = UnityObjectToWorldNormal(v.normal);
                o.wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.color = v.color;
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                float3 n = normalize(i.n);
                half4 surf = tex2D(_MainTex, i.uv);
                // relief from the height in alpha (screen-space derivatives: no tangents needed, works on any mesh)
                float3 dpdx = ddx(i.wp), dpdy = ddy(i.wp);
                float3 r1 = cross(dpdy, n), r2 = cross(n, dpdx);
                float det = dot(dpdx, r1);
                float3 grad = sign(det) * (ddx(surf.a) * r1 + ddy(surf.a) * r2);
                float3 bumped = normalize(abs(det) * n - grad * 0.012 * max(_Bump, 0.001));   // height 1 = 12 mm of relief at _Bump 1
                n = normalize(lerp(n, bumped, saturate(_Bump) * _TexAmount));
                half detail = lerp(1, surf.r * 1.6, _TexAmount);
                half ndl = saturate((dot(n, normalize(_LightDir.xyz)) + _Wrap) / (1 + _Wrap));   // wrap 1: faces turned away still read
                half3 c = (_Color.rgb * i.color.rgb * (0.35 + 0.75 * ndl) + _GlowColor.rgb * i.color.a * (0.4 + 0.6 * (1 - ndl))) * detail;
                return half4(c, 1);
            }
            ENDCG
        }
    }
    Fallback Off
}
