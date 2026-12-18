// Copyright (c) 2026 Cobalt Graphics. All rights reserved.
// Cobalt VFX - the demo scenes' night sky (skybox): a gradient from a glowing horizon to a dark zenith, stars and a moon with a
// halo. Procedural, no textures. Built-in pipeline and URP.
Shader "Cobalt VFX/Demo/Night Sky"
{
    Properties
    {
        _Zenith ("Zenith", Color) = (0.005, 0.008, 0.02, 1)
        _Horizon ("Horizon", Color) = (0.03, 0.05, 0.1, 1)
        _MoonDir ("Moon Direction", Vector) = (-0.35, 0.42, 0.84, 0)
        [HDR] _MoonColor ("Moon Colour", Color) = (0.9, 0.95, 1.2, 1)
        _Stars ("Stars", Range(0, 3)) = 1
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            half4 _Zenith, _Horizon, _MoonColor;
            float4 _MoonDir;
            half _Stars;

            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };

            v2f vert(float4 vertex : POSITION)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(vertex);
                o.dir = vertex.xyz;
                return o;
            }

            float hash(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            half4 frag(v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                half h = saturate(d.y);
                half3 col = lerp(_Horizon.rgb, _Zenith.rgb, pow(h, 0.42));
                col = lerp(col, _Horizon.rgb * 0.6, saturate(-d.y * 6));
                float3 p = d * 240;
                float3 cell = floor(p);
                float star = step(0.9982, hash(cell)) * smoothstep(0.32, 0.0, length(frac(p) - 0.5));
                col += star * _Stars * h * (0.6 + 0.4 * hash(cell + 7));
                half m = saturate(dot(d, normalize(_MoonDir.xyz)));
                col += _MoonColor.rgb * (smoothstep(0.99935, 0.9996, m) * 1.6 + pow(m, 900) * 0.35 + pow(m, 50) * 0.07);
                return half4(col, 1);
            }
            ENDCG
        }
    }
    Fallback Off
}
