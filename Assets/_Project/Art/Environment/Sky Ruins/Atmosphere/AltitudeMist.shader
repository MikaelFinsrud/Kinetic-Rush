Shader "Kinetic Rush/Altitude Mist"
{
    Properties { _Color ("Mist", Color) = (.78,.86,1,.85) }
    SubShader
    {
        Tags { "Queue"="Transparent-90" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            half4 _Color;
            float4 vert(float3 position : POSITION) : SV_POSITION
            {
                return TransformObjectToHClip(position);
            }
            half4 frag(float4 position : SV_POSITION) : SV_Target
            {
                float2 uv = position.xy / _ScaledScreenParams.xy;
                float depth = SampleSceneDepth(uv);
                #if UNITY_REVERSED_Z
                    if (depth <= 0) discard;
                #else
                    if (depth >= 1) discard;
                    depth = lerp(UNITY_NEAR_CLIP_VALUE,1,depth);
                #endif
                float3 world = ComputeWorldSpacePosition(uv,depth,UNITY_MATRIX_I_VP);
                half amount = smoothstep(0,22,-world.y);
                return half4(_Color.rgb,_Color.a * amount);
            }
            ENDHLSL
        }
    }
}
