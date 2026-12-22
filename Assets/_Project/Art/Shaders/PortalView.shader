Shader "Kinetic Rush/Portal View"
{
    Properties { _MainTex ("Exit camera", 2D) = "black" {} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+10" }
        Pass
        {
            Cull Off
            // Clamp depth at the near plane while preserving the projected aperture.
            ZClip Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            struct Varyings { float4 position : SV_POSITION; float2 local : TEXCOORD0; };
            Varyings Vert(float3 position : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.position = TransformObjectToHClip(position);
                o.local = uv * 2 - 1;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                clip(1 - dot(i.local, i.local));
                return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, GetNormalizedScreenSpaceUV(i.position));
            }
            ENDHLSL
        }
    }
}
