Shader "Kinetic Rush/Push Pull Spark"
{
    Properties { _MainTex ("Radial falloff", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            float4 _Wave; // RGB is zero for sparks, otherwise W is normalized shell age.

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            Varyings Vert(float4 position : POSITION, float2 uv : TEXCOORD0, half4 color : COLOR)
            {
                Varyings output;
                output.position = TransformObjectToHClip(position.xyz);
                if (_Wave.b > 0)
                {
                    // Give the shell depth toward the viewer on sloped surfaces.
                    // Moving along the view ray preserves its projected radius.
                    float3 view = TransformWorldToView(TransformObjectToWorld(position.xyz));
                    float diameter = length(TransformObjectToWorldDir(float3(1, 0, 0), false));
                    float lift = min(diameter * 0.18, max(0, -view.z - _ProjectionParams.y - 0.01));
                    view *= 1 - lift / max(0.01, -view.z);
                    output.position = TransformWViewToHClip(view);
                }
                output.uv = uv;
                output.color = color;
                return output;
            }

            half3 Shockwave(float2 p)
            {
                float t = _Wave.w;
                float radius = lerp(0.11, 0.94, 1 - pow(1 - t, 3));
                float r = length(p);
                float2 dir = p / max(r, 0.001);
                // Uneven filaments break away from the leading edge as it expands.
                float ripple = sin(13 * dir.x + 17 * dir.y + 7 * t)
                    * sin(23 * dir.x - 8 * dir.y - 12 * t);
                float edge = r - radius + ripple * (0.006 + t * 0.028);
                float rim = exp2(-abs(edge) * 115);
                float halo = exp2(-abs(edge) * 19);
                float shell = pow(saturate(r / radius), 4) * (1 - smoothstep(-0.02, 0.0, edge));
                float echo = exp2(-abs(edge + 0.12 * radius + ripple * 0.035) * 95);
                float breakup = smoothstep(-1.0, 0.1, ripple + 0.8 - t * 1.4);
                float fade = (1 - smoothstep(0.18, 1.0, t)) * (1 - smoothstep(0.95, 1.0, r));
                float glint = pow(saturate(dot(dir, float2(-0.6, 0.8))), 18);
                float light = (rim * 3 + halo * 0.65 + echo * 1.6) * breakup + shell * (0.45 + glint);
                return fade * (_Wave.rgb * light + (0.55 + glint) * rim * breakup);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                if (_Wave.b > 0)
                    return half4(Shockwave(input.uv * 2 - 1), 0);

                half glow = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv).r;
                half core = glow * glow * glow;
                half3 light = input.color.rgb * (3.4h * glow + 6.0h * core) + 2.7h * core * glow;
                return half4(light * input.color.a, 0);
            }
            ENDHLSL
        }
    }
}
