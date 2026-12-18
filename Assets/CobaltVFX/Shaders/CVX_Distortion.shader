// Copyright (c) 2026 Cobalt Graphics. All rights reserved.
// Cobalt VFX - heat distortion: bends the scene behind a particle (heat haze over fire, the refracting ring of a shock wave).
// The mask texture's alpha times the particle's alpha is the strength; the offset comes from scrolling noise, or points away
// from the centre for rings (_Radial).
// URP: needs "Opaque Texture" enabled on the pipeline asset. Built-in: uses a GrabPass. VfxQuality sets _CVXDistortion to 1 when
// the scene colour is available; without it the effect draws nothing (it never shows a wrong picture).
Shader "Cobalt VFX/Distortion"
{
    Properties
    {
        _MainTex ("Mask (A)", 2D) = "white" {}
        _NoiseTex ("Noise", 2D) = "gray" {}
        _Strength ("Strength", Range(0, 0.25)) = 0.04
        _Scroll ("Noise (tiling xy, speed zw)", Vector) = (2, 2, 0.15, 0.5)
        _Radial ("Radial (0 = noise, 1 = away from centre)", Range(0, 1)) = 0
    }

    CGINCLUDE
    #include "UnityCG.cginc"
    sampler2D _MainTex, _NoiseTex;
    float4 _Scroll;
    half _Strength, _Radial;
    float _CVXDistortion;

    struct appdata { float4 vertex : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
    struct v2f { float4 pos : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; float4 screen : TEXCOORD1; };

    float2 Offset(v2f i, out half mask)
    {
        mask = tex2D(_MainTex, i.uv).a * i.color.a;
        half n1 = tex2D(_NoiseTex, i.uv * _Scroll.xy + _Time.y * _Scroll.zw).r;
        half n2 = tex2D(_NoiseTex, i.uv * _Scroll.xy * 1.37 - _Time.y * _Scroll.zw * 0.8 + 0.37).r;
        half2 wobble = half2(sqrt(n1), sqrt(n2)) * 2.3 - 1;       // the noise is sampled in linear space
        float2 away = i.uv - 0.5;
        away = away / max(length(away), 1e-3);
        return lerp(wobble, away, _Radial) * _Strength * mask * _CVXDistortion;
    }
    ENDCG

    // ---- URP: the camera opaque texture ---------------------------------------------------------------------------------
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-20" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            sampler2D _CameraOpaqueTexture;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv = v.uv;
                o.screen = ComputeScreenPos(o.pos);
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                half mask;
                float2 offset = Offset(i, mask);
                half3 scene = tex2D(_CameraOpaqueTexture, i.screen.xy / i.screen.w + offset).rgb;
                return half4(scene, saturate(mask * 6) * _CVXDistortion);
            }
            ENDCG
        }
    }

    // ---- Built-in pipeline: grab pass -----------------------------------------------------------------------------------
    SubShader
    {
        Tags { "Queue" = "Transparent-20" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        GrabPass { "_CVXGrabTexture" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            sampler2D _CVXGrabTexture;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv = v.uv;
                o.screen = ComputeGrabScreenPos(o.pos);
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                half mask;
                float2 offset = Offset(i, mask);
                half3 scene = tex2D(_CVXGrabTexture, i.screen.xy / i.screen.w + offset).rgb;
                return half4(scene, saturate(mask * 6) * _CVXDistortion);
            }
            ENDCG
        }
    }
    Fallback Off
}
