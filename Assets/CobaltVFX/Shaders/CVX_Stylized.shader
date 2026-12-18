// Copyright (c) 2026 Cobalt Graphics. All rights reserved.
// Cobalt VFX - stylised effects. The texture is a grey shape (white = hottest / densest); the shader gives it
// life: scrolling noise wobbles it, the particle's alpha (its remaining life) dissolves it through noise from the faint parts
// inward, and its brightness is mapped to three colours with soft toon steps (edge -> body -> core) built from the particle
// colour. Mostly opaque (premultiplied), so the shapes read on any background, bright or dark; HDR intensity feeds bloom.
// Needs the particle vertex stream StableRandom.x in TEXCOORD0.z (set by the builder) so every particle wobbles differently.
// Soft particles when the camera depth texture is available (see VfxQuality). Built-in pipeline and URP.
Shader "Cobalt VFX/Stylized"
{
    Properties
    {
        _MainTex ("Shape (A)", 2D) = "black" {}
        _NoiseTex ("Noise", 2D) = "gray" {}
        _Intensity ("Intensity (HDR)", Float) = 2
        _Opacity ("Opacity (0 = additive)", Range(0, 1)) = 0.85
        _Steps ("Colour Steps (edge to body, body to core, softness)", Vector) = (0.3, 0.72, 0.1, 0)
        _EdgeMul ("Edge Darkness", Range(0, 1.5)) = 0.9
        _EdgeSat ("Edge Saturation", Range(0, 1)) = 1
        _CoreMix ("Core Whiteness", Range(0, 1)) = 0.75
        _Distort ("Wobble (tiling xy, speed z, strength w)", Vector) = (0.6, 0.6, 0.5, 0.02)
        _Erode ("Dissolve Over Life", Range(0, 2)) = 1
        _Soft ("Dissolve Softness", Range(0.01, 0.6)) = 0.08
        _Cool ("Cooling Over Life", Range(0, 1)) = 0.35
        _SoftDistance ("Soft Particle Distance", Range(0.05, 3)) = 0.4
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex, _NoiseTex;
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            float4 _Steps, _Distort;
            half _Intensity, _Opacity, _EdgeMul, _EdgeSat, _CoreMix, _Erode, _Soft, _Cool, _SoftDistance;
            float _CVXSoft;

            struct appdata { float4 vertex : POSITION; half4 color : COLOR; float4 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; half4 color : COLOR; float4 uv : TEXCOORD0; float4 proj : TEXCOORD1; };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv = v.uv;
                o.proj = ComputeScreenPos(o.pos);
                o.proj.z = -UnityObjectToViewPos(v.vertex).z;
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                float seed = i.uv.z;
                float2 nuv = i.uv.xy * _Distort.xy * 4 + float2(seed * 7.31, seed * 3.17 - _Time.y * _Distort.z);
                half n1 = sqrt(tex2D(_NoiseTex, nuv).r);                      // the noise is sampled in linear space
                half n2 = sqrt(tex2D(_NoiseTex, nuv * 1.37 + 0.41).r);
                float2 uv = i.uv.xy + (half2(n1, n2) * 2.3 - 1) * _Distort.w;
                half shapeL = tex2D(_MainTex, uv).a;
                half gone = 1 - i.color.a;
                half cut = gone * _Erode * (0.45 + n2 * 0.9);
                half shape = saturate((shapeL - cut) / _Soft) * saturate(i.color.a * 6);
                if (_CVXSoft > 0.5)
                {
                    float sceneZ = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(i.proj)));
                    shape *= saturate((sceneZ - i.proj.z) / _SoftDistance);
                }
                half heat = shapeL - gone * _Cool;
                half3 tint = i.color.rgb;
                half3 edge = lerp(tint, tint * tint, _EdgeSat) * _EdgeMul;
                half3 core = lerp(tint, half3(1, 1, 1), _CoreMix);
                half toBody = smoothstep(_Steps.x - _Steps.z, _Steps.x + _Steps.z, heat);
                half toCore = smoothstep(_Steps.y - _Steps.z, _Steps.y + _Steps.z, heat);
                half3 col = lerp(lerp(edge, tint, toBody), core, toCore);
                return half4(col * _Intensity * shape, shape * _Opacity);
            }
            ENDCG
        }
    }
    Fallback Off
}
