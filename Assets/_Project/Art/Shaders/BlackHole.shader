Shader "Kinetic Rush/Black Hole"
{
    Properties
    {
        [Toggle] _Core ("Black core", Float) = 0
        _Bend ("Light bending", Range(0, 0.4)) = 0.19
        _Twist ("Swirl", Range(-0.5,0.5)) = 0.14
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-100" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Core, _Bend, _Twist;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            Varyings Vert(float3 positionOS : POSITION)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(positionOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                if (_Core > 0.5) return half4(0,0,0,1);
                if (_CameraOpaqueTexture_TexelSize.z <= 1) return 0;
                float3 center = TransformObjectToWorld(float3(0,0,0));
                float3 normal = normalize(i.positionWS - center);
                float facing = saturate(dot(normal, GetWorldSpaceNormalizeViewDir(i.positionWS)));
                float2 uv = GetNormalizedScreenSpaceUV(i.positionCS);
                float4 pivot = ComputeScreenPos(TransformWorldToHClip(center));
                float2 delta = uv - pivot.xy / max(pivot.w, 0.001);
                float aspect = _ScaledScreenParams.x / _ScaledScreenParams.y;
                float2 tangent = float2(-delta.y / aspect, delta.x * aspect);
                // Bend the background most near the core and match it at the outer silhouette.
                float weight = facing * facing;
                float2 offset = (delta * _Bend + tangent * _Twist) * weight * weight;
                return half4(SampleSceneColor(saturate(uv + offset)), smoothstep(0, 0.35, facing));
            }
            ENDHLSL
        }
    }
}
