Shader "Kinetic Rush/Overdrive"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+10" "RenderType"="Transparent" }
        Pass
        {
            Blend One One
            ColorMask RGB
            Cull Off
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            Varyings Vert(float3 position : POSITION, float2 uv : TEXCOORD0, half4 color : COLOR)
            {
                Varyings o;
                o.position = TransformObjectToHClip(position);
                o.uv = uv;
                o.color = color;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float d = abs(2 * i.uv.y - 1);
                float aa = max(fwidth(d), 0.01);
                float core = saturate((0.095 - d) / aa + 0.5) * saturate(0.24 / aa);
                float halo = pow(saturate(1 - d), 3);
                float pulse = pow(frac(i.uv.x - _Time.y * 4), 6);
                half3 light = i.color.rgb * (halo * 0.8 + core * 2) + core * 0.42;
                return half4(light * i.color.a * (1 + pulse), 0);
            }
            ENDHLSL
        }
    }
}
