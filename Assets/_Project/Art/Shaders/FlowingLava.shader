Shader "Kinetic Rush/Flowing Lava"
{
    Properties
    {
        [MainTexture][NoScaleOffset] _BaseMap ("Crust", 2D) = "white" {}
        [NoScaleOffset][Normal] _BumpMap ("Surface normal", 2D) = "bump" {}
        [NoScaleOffset] _HeightMap ("Crust height", 2D) = "gray" {}
        [NoScaleOffset] _MetallicGlossMap ("Metallic and smoothness", 2D) = "black" {}
        [NoScaleOffset] _OcclusionMap ("Occlusion", 2D) = "white" {}
        [NoScaleOffset] _EmissionMap ("Molten channels", 2D) = "black" {}
        [HDR] _EmissionColor ("Emission tint and intensity", Color) = (3,2,1,1)
        _TileSize ("Metres per tile", Range(0.5, 24)) = 6
        _Flow ("Flow in metres per second (XY)", Vector) = (0.105,0.04,0,0)
        _Distortion ("Flow distortion", Range(0,0.1)) = 0.027
        _Pulse ("Heat variation", Range(0,1)) = 0.45
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _Flow;
            half4 _EmissionColor;
            float _TileSize, _Distortion, _Pulse;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "Lava"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DistanceFog.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);
            TEXTURE2D(_HeightMap);
            TEXTURE2D(_MetallicGlossMap);
            TEXTURE2D(_OcclusionMap);
            TEXTURE2D(_EmissionMap);

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half3 tangentWS : TEXCOORD2;
                float3 positionWS : TEXCOORD3;
            };

            Varyings Vert(float3 positionOS : POSITION, float3 normalOS : NORMAL)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(positionOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(normalOS);
                // Continue the XZ projection over the rim of the unit cube. Neighbouring
                // pools share the same phase, even with different scales and yaw.
                float drop = (0.5 - positionOS.y) * length(TransformObjectToWorldDir(float3(0,1,0), false));
                output.uv = (output.positionWS.xz + output.normalWS.xz * drop) / max(0.01, _TileSize);
                float3 n = output.normalWS;
                output.tangentWS = float3(1,0,0) - n.x * (n + float3(0,1,0)) / max(0.001, 1 + n.y);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float t = _Time.y;
                float2 drift = _Flow.xy * t / max(0.01, _TileSize);
                float2 uv = input.uv - drift;
                // Counterflow in the source height map bends the entire material together.
                half height = SAMPLE_TEXTURE2D(_HeightMap, sampler_BaseMap, input.uv * 0.73 + drift.yx).r;
                float2 wave = sin(uv.yx * float2(9,13) + t * float2(0.61,-0.47) + height * 3);
                uv += _Distortion * wave;
                half3 crust = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb;
                half3 glow = SAMPLE_TEXTURE2D(_EmissionMap, sampler_BaseMap, uv).rgb;
                half3 bump = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BaseMap, uv));
                half4 metal = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_BaseMap, uv);
                half ao = SAMPLE_TEXTURE2D(_OcclusionMap, sampler_BaseMap, uv).g;
                half3 n = normalize(input.normalWS * bump.z + input.tangentWS * bump.x
                                    + cross(input.tangentWS, input.normalWS) * bump.y);
                Light sun = GetMainLight();
                half3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half diffuse = saturate(dot(n, sun.direction));
                half specular = pow(saturate(dot(n, SafeNormalize(view + sun.direction))), 24.0h);
                half3 lit = crust * (0.32h * ao + 0.36h * diffuse * sun.color);
                lit += specular * metal.a * lerp(0.03h, 0.15h, metal.r) * sun.color;
                half heat = 1.0h + _Pulse * (wave.x * 0.45h + wave.y * 0.55h);
                half3 color = lit + glow * _EmissionColor.rgb * heat;
                return half4(BlendDistanceFog(color, input.positionCS) * GetPreExposureMultiplier(), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            float4 DepthVert(float3 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS); }
            half4 DepthFrag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
