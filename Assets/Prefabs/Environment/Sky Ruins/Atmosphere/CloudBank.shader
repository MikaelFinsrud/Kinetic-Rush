Shader "Kinetic Rush/Cloud Bank"
{
    Properties
    {
        _MainTex ("Painted cloud", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,.85)
    }
    SubShader
    {
        Tags { "Queue"="Transparent-50" "RenderType"="Transparent" }
        Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            half4 _Color;
            struct Varyings { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; UNITY_FOG_COORDS(1) };
            Varyings vert(appdata_base v)
            {
                Varyings o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half4 cloud = tex2D(_MainTex,i.uv);
                cloud.rgb = lerp(cloud.rgb * half3(1.12,1.23,1.53),half3(.54,.66,.94),.32);
                cloud *= _Color;
                // Preserve some painted detail at the horizon.
                half4 hazy = cloud;
                UNITY_APPLY_FOG(i.fogCoord, hazy);
                return lerp(cloud, hazy, 0.65h);
            }
            ENDCG
        }
    }
}
