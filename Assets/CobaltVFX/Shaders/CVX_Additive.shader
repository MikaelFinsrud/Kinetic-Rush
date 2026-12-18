// Copyright (c) 2026 Cobalt Graphics. All rights reserved.
// Cobalt VFX - additive particle shader with HDR intensity (feeds bloom) and optional alpha erosion: the particle colour's alpha
// becomes an erosion threshold, so shapes break up as they fade instead of only getting transparent. A plain unlit pass without a
// LightMode tag, so it renders in the Built-in pipeline and in URP (SRPDefaultUnlit).
Shader "Cobalt VFX/Additive"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        [HDR] _TintColor ("Tint", Color) = (1, 1, 1, 1)
        _Intensity ("Intensity (HDR)", Range(0, 20)) = 2
        [Toggle(CVX_EROSION)] _Erosion ("Alpha Erosion", Float) = 0
        _Softness ("Erosion Softness", Range(0.01, 1)) = 0.2
        _SoftDistance ("Soft Particle Distance (small for ground decals)", Range(0.01, 3)) = 0.35
        [Toggle] _ShapeFromAlpha ("Shape From Alpha Only (grey shape sheets)", Float) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Pass
        {
            Blend One One
            ZWrite Off
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_particles
            #pragma shader_feature_local CVX_EROSION
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            half4 _TintColor;
            half _Intensity;
            half _Softness;
            half _SoftDistance, _ShapeFromAlpha;
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            float _CVXSoft;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; float4 proj : TEXCOORD1; };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.color = v.color;
                o.proj = ComputeScreenPos(o.pos);
                o.proj.z = -UnityObjectToViewPos(v.vertex).z;
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                half4 t = tex2D(_MainTex, i.uv);
                half a = t.a;
            #if CVX_EROSION
                half threshold = 1 - i.color.a;
                a = saturate((a - threshold) / _Softness);
            #else
                a *= i.color.a;
            #endif
                if (_CVXSoft > 0.5)   // soft particles: fade where the particle meets the scene
                {
                    float sceneZ = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(i.proj)));
                    a *= saturate((sceneZ - i.proj.z) / _SoftDistance);
                }
                half3 c = lerp(t.rgb, half3(1, 1, 1), _ShapeFromAlpha) * i.color.rgb * _TintColor.rgb * _Intensity * a;
                return half4(c, 1);
            }
            ENDCG
        }
    }
    Fallback Off
}
