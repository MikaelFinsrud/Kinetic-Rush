// Copyright (c) 2026 Cobalt Graphics. All rights reserved.
// Cobalt VFX - scrolling energy for mesh effects (shock rings, domes, pillars, tornados): two noise layers pan across the mesh
// UVs and are shaped by an optional mask, an edge fade along V and an optional rim; the vertex colour tints it and its alpha
// erodes it (a mesh particle's colour over lifetime drives both). Additive; Built-in pipeline and URP.
Shader "Cobalt VFX/Scroll"
{
    Properties
    {
        _MainTex ("Mask (A)", 2D) = "white" {}
        _NoiseTex ("Noise", 2D) = "gray" {}
        _Layer1 ("Layer 1 (tiling xy, speed zw)", Vector) = (3, 1, 0, -1.2)
        _Layer2 ("Layer 2 (tiling xy, speed zw)", Vector) = (5, 2, 0.3, -2.1)
        _Intensity ("Intensity", Float) = 3
        _Power ("Contrast", Range(0.5, 6)) = 2
        _Core ("Hot Core", Float) = 1
        _EdgeFade ("Fade Along V (start, end)", Vector) = (0.15, 0.4, 0, 0)
        _Rim ("Rim Power (0 = off)", Range(0, 8)) = 0
        _Erode ("Erosion By Alpha", Range(0, 1.5)) = 0.9
    }
    SubShader
    {
        Tags { "Queue" = "Transparent+12" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Blend One One
            ZWrite Off
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex, _NoiseTex;
            float4 _Layer1, _Layer2, _EdgeFade;
            half _Intensity, _Power, _Core, _Rim, _Erode;

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; half rim : TEXCOORD1; };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv = v.uv;
                float3 n = UnityObjectToWorldNormal(v.normal);
                float3 view = normalize(WorldSpaceViewDir(v.vertex));
                o.rim = 1 - abs(dot(n, view));
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                half n1 = tex2D(_NoiseTex, i.uv * _Layer1.xy + _Time.y * _Layer1.zw).r;
                half n2 = tex2D(_NoiseTex, i.uv * _Layer2.xy + _Time.y * _Layer2.zw).r;
                half shape = tex2D(_MainTex, i.uv).a;
                half fadeV = smoothstep(0, max(_EdgeFade.x, 1e-3), i.uv.y) * smoothstep(0, max(_EdgeFade.y, 1e-3), 1 - i.uv.y);
                half rim = _Rim > 0 ? pow(saturate(i.rim), _Rim) : 1;
                // the noise is sampled in linear space (dark-heavy): the geometric mean of the two layers, rescaled to ~0.5
                half n = sqrt(n1 * n2) * 2.7;
                half e = saturate(n * shape * fadeV * rim + rim * (_Rim > 0 ? 0.25 : 0) - (1 - i.color.a) * _Erode);
                half a = pow(e, _Power);
                half3 c = i.color.rgb * _Intensity * a + lerp(i.color.rgb, half3(1, 1, 1), 0.5) * _Core * a * a * a;
                return half4(c, 1);
            }
            ENDCG
        }
    }
    Fallback Off
}
