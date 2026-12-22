Shader "Kinetic Rush/Breakable Glass"
{
    Properties
    {
        _ColorMap ("Castle glass", 2D) = "white" {}
        _OpacityMap ("Castle leadwork", 2D) = "white" {}
        _Tint ("Glass tint and opacity", Color) = (.31,.66,.83,.38)
        _TileSize ("Texture repeat (metres)", Range(.5,8)) = 3
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_ColorMap); SAMPLER(sampler_ColorMap);
            TEXTURE2D(_OpacityMap); SAMPLER(sampler_OpacityMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
                float _TileSize;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 viewWS : TEXCOORD2;
                float edge : TEXCOORD3;
            };

            Varyings Vert(float3 p : POSITION, float3 normal : NORMAL)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(p);
                o.normalWS = TransformObjectToWorldNormal(normal);
                o.viewWS = GetWorldSpaceViewDir(TransformObjectToWorld(p));
                // Anchor both faces at the lower left of the unit box. Keep diamonds square.
                float2 metres = float2(length(UNITY_MATRIX_M._m00_m10_m20), length(UNITY_MATRIX_M._m01_m11_m21));
                o.uv = (p.xy + .5) * metres / _TileSize;
                o.edge = 1 - abs(normal.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half3 glass = SAMPLE_TEXTURE2D(_ColorMap, sampler_ColorMap, i.uv).rgb;
                half mask = SAMPLE_TEXTURE2D(_OpacityMap, sampler_OpacityMap, i.uv).r;
                half lead = max(i.edge, smoothstep(.71,.96,mask));
                half rim = pow(1-saturate(dot(normalize(i.viewWS), normalize(i.normalWS))),3);
                half3 pane = _Tint.rgb * (glass * 3 + .4) + rim * .5;
                return half4(lerp(pane,glass * .45,lead),lerp(_Tint.a + rim * .35,1,lead));
            }
            ENDHLSL
        }
    }
}
