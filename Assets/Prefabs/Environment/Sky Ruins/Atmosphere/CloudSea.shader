Shader "Kinetic Rush/Cloud Sea"
{
    Properties
    {
        _Tex ("Castle sky", Cube) = "" {}
        _Tint ("Sky tint", Color) = (.5,.5,.5,1)
        _Exposure ("Exposure", Float) = 1
        _Clouds ("Cloud noise", 2D) = "white" {}
        _Lower ("Lower altitude", Float) = -115
        _Upper ("Upper altitude", Float) = -64
        _Wind ("Lower and upper wind (XZ)", Vector) = (.36,.07,.65,-.12)
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            samplerCUBE _Tex;
            sampler2D _Clouds;
            half4 _Tex_HDR, _Tint;
            float4 _Wind;
            float _Lower, _Upper, _Exposure;
            struct Varyings { float4 pos : SV_POSITION; float3 ray : TEXCOORD0; };
            Varyings vert(float4 vertex : POSITION)
            {
                Varyings o;
                o.pos = UnityObjectToClipPos(vertex);
                o.ray = vertex.xyz;
                return o;
            }

            half density(float2 uv)
            {
                half baseNoise = tex2D(_Clouds, uv).r;
                half detail = tex2D(_Clouds, uv.yx * 3.73).r;
                return baseNoise * .69 + detail * .31;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 ray = normalize(i.ray);
                half3 sky = DecodeHDR(texCUBE(_Tex, ray), _Tex_HDR)
                    * _Tint.rgb * unity_ColorSpaceDouble.rgb * _Exposure;
                half3 haze = half3(.58,.71,.95);
                sky = lerp(haze, sky, smoothstep(-.06,.27,ray.y));
                if (ray.y >= 0) return half4(sky,1);

                // Intersect two horizontal world planes without finite mesh edges.
                float2 slope = ray.xz / max(-ray.y,.025);
                float3 eye = _WorldSpaceCameraPos;
                float2 lower = eye.xz + slope * (eye.y - _Lower) - _Time.y * _Wind.xy;
                float2 upper = eye.xz + slope * (eye.y - _Upper) - _Time.y * _Wind.zw;
                float2 farPlane = eye.xz + slope * (eye.y + 240);
                half distant = density(farPlane / 860);
                half low = density(lower / 310);
                half high = density(upper / 190);
                half3 sea = lerp(half3(.10,.21,.47), half3(.39,.51,.78), distant);
                sea = lerp(sea, half3(.70,.76,.94), smoothstep(.18,.92,low));
                half3 tops = lerp(half3(.27,.39,.66), half3(1,.91,.84), smoothstep(.32,.96,high));
                sea = lerp(sea,tops,smoothstep(.16,.55,high));
                return half4(lerp(sky,sea,smoothstep(0,.32,-ray.y)),1);
            }
            ENDCG
        }
    }
}
