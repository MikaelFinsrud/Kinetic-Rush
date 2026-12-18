// Copyright (c) 2026 Cobalt Graphics. All rights reserved.
// Cobalt VFX - alpha-blended particle shader (smoke, scorch, debris) with optional alpha erosion driven by the particle colour's
// alpha. Built-in and URP (plain unlit pass).
Shader "Cobalt VFX/Alpha Blended"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _TintColor ("Tint", Color) = (1, 1, 1, 1)
        _Brightness ("Brightness", Range(0, 8)) = 1
        [Toggle(CVX_EROSION)] _Erosion ("Alpha Erosion", Float) = 0
        _Softness ("Erosion Softness", Range(0.01, 1)) = 0.25
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local CVX_EROSION
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            half4 _TintColor;
            half _Brightness;
            half _Softness;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.color = v.color;
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                half4 t = tex2D(_MainTex, i.uv);
                half a = t.a * _TintColor.a;
            #if CVX_EROSION
                half threshold = 1 - i.color.a;
                a = saturate((a - threshold) / _Softness);
            #else
                a *= i.color.a;
            #endif
                return half4(t.rgb * i.color.rgb * _TintColor.rgb * _Brightness, a);
            }
            ENDCG
        }
    }
    Fallback Off
}
