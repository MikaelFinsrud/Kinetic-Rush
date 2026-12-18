// Copyright (c) 2026 Cobalt Graphics. All rights reserved.
// Cobalt VFX - flipbook fire and smoke for the simulated sheets (R = heat, G = lighting, A = density). Premultiplied blending:
// fire is added, smoke occludes, so one particle goes from a white-hot ball to dark smoke. Frames are blended (needs the
// particle vertex streams UV2 + AnimBlend, set by the builder). The particle colour tints the fire (or the smoke, see
// _VertexSmoke); its alpha is the particle's life: as it drops the heat cools and the density erodes. The smoke is lit from
// inside by the fire near it (_Glow) and the particle fades where it meets the scene (soft particles, when the camera depth
// texture is available - see VfxQuality). Works in the Built-in pipeline and URP (plain unlit pass).
Shader "Cobalt VFX/Flipbook Fire"
{
    Properties
    {
        _MainTex ("Flipbook (R heat, G light, A density)", 2D) = "black" {}
        _Intensity ("Fire Intensity", Float) = 2.5
        _Core ("White-hot Core", Float) = 1.5
        _HeatPower ("Heat Contrast", Range(0.3, 4)) = 1.2
        _Cool ("Cooling Over Life", Range(0, 1.5)) = 0.4
        _Erode ("Erosion Over Life", Range(0, 1.5)) = 0.5
        _Soft ("Erosion Softness", Range(0.02, 1)) = 0.5
        _Opacity ("Fire Opacity (0 = pure additive)", Range(0, 1)) = 0
        _SmokeColor ("Smoke Colour (A = opacity)", Color) = (0.12, 0.11, 0.1, 0)
        _Glow ("Smoke Lit By Fire", Range(0, 4)) = 0
        [Toggle] _VertexSmoke ("Particle Colour Tints Smoke", Float) = 0
        _SoftDistance ("Soft Particle Distance", Range(0.05, 3)) = 0.5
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

            sampler2D _MainTex;
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            half _Intensity, _Core, _HeatPower, _Cool, _Erode, _Soft, _VertexSmoke, _Opacity, _Glow, _SoftDistance;
            half4 _SmokeColor;
            float _CVXSoft;

            struct appdata { float4 vertex : POSITION; half4 color : COLOR; float4 uv : TEXCOORD0; float blend : TEXCOORD1; };
            struct v2f { float4 pos : SV_POSITION; half4 color : COLOR; float4 uv : TEXCOORD0; half blend : TEXCOORD1; float4 proj : TEXCOORD2; };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv = v.uv;
                o.blend = v.blend;
                o.proj = ComputeScreenPos(o.pos);
                o.proj.z = -UnityObjectToViewPos(v.vertex).z;
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                half4 t = lerp(tex2D(_MainTex, i.uv.xy), tex2D(_MainTex, i.uv.zw), saturate(i.blend));
                half life = i.color.a;
                half gone = 1 - life;
                half dens = saturate((t.a - gone * _Erode) / _Soft) * saturate(t.a * 4) * saturate(life * 5);
                if (_CVXSoft > 0.5)
                {
                    float sceneZ = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(i.proj)));
                    dens *= saturate((sceneZ - i.proj.z) / _SoftDistance);
                }
                half heat = saturate(t.r - gone * _Cool);
                half3 tint = i.color.rgb;
                // hue shifts with heat inside every sprite: deep saturated edge -> the particle colour -> a pale hot core
                half3 edge = lerp(tint * tint, tint, 0.4);
                half3 hot = lerp(tint, half3(1, 1, 1), 0.45);            // hotter regions turn pale, whatever the palette
                half3 body = lerp(lerp(edge, tint, saturate(heat * 1.8)), hot, saturate(heat * 2.2 - 1.1));
                half3 fire = body * _Intensity * pow(heat, _HeatPower) + hot * _Core * heat * heat * heat;
                fire *= (1 - _VertexSmoke);
                half smoke = dens * _SmokeColor.a * (1 - saturate(heat * 2.5) * (1 - _VertexSmoke)) * lerp(1, saturate(life * 1.2), _VertexSmoke);
                half3 smokeRgb = _SmokeColor.rgb * lerp(half3(1, 1, 1), tint, _VertexSmoke) * (0.25 + 0.9 * t.g);
                // the fire lights the smoke around it: a blurred copy of the heat (a high mip of the same sheet)
                half nearHeat = tex2Dlod(_MainTex, float4(i.uv.xy, 0, 3.5)).r;
                smokeRgb += tint * saturate(nearHeat - gone * _Cool) * _Glow * (1 - _VertexSmoke);
                // a little opacity under the flames keeps dim edges from turning pink over a bright or bluish background
                half cover = max(smoke, dens * _Opacity * (1 - _VertexSmoke));
                return half4(fire * dens + smokeRgb * smoke, cover);
            }
            ENDCG
        }
    }
    Fallback Off
}
