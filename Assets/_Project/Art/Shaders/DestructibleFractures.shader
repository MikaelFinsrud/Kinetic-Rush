Shader "Hidden/Kinetic Rush/Destructible Fractures"
{
    Properties
    {
        _FractureScale ("Scale", Float) = 0
        _FractureTint ("Tint", Color) = (0.4,1,0.82,1)
        _FractureDensity ("Density", Float) = 3
        _FractureWidth ("Width", Float) = 0.005
        _FractureCoverage ("Coverage", Float) = 0.58
        _FractureWarp ("Warp", Float) = 0.15
        _FractureSeed ("Seed", Float) = 1
        _FractureGlow ("Intensity", Float) = 1
        _FractureSpread ("Spread", Float) = 0.025
        _FractureGlowDensity ("Glow density", Float) = 0.7
        _FractureContrast ("Edge contrast", Float) = 0.5
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+50" }
        Pass
        {
            ZWrite Off
            Offset -1, -1
            Blend One OneMinusSrcAlpha
            ColorMask RGB
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _FractureTint;
                float _FractureScale;
                float _FractureDensity, _FractureWidth, _FractureCoverage, _FractureWarp, _FractureSeed;
                float _FractureGlow, _FractureSpread, _FractureGlowDensity, _FractureContrast;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 surfacePos : TEXCOORD0;
            };

            Varyings Vert(float3 vertex : POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(vertex);
                // Preserve surface distance under non-uniform scale, including the thin glass.
                float3 scale = float3(length(UNITY_MATRIX_M._m00_m10_m20),
                    length(UNITY_MATRIX_M._m01_m11_m21), length(UNITY_MATRIX_M._m02_m12_m22));
                o.surfacePos = vertex * scale * _FractureScale;
                return o;
            }

            float3 hash3(float3 p)
            {
                p = frac(p * float3(.1031,.11369,.13787));
                p += dot(p, p.yxz + 19.19);
                return frac((p.xxy + p.yxx) * p.zyx);
            }

            float3 noise3(float3 p)
            {
                float3 i = floor(p), f = frac(p);
                return lerp(
                    lerp(lerp(hash3(i), hash3(i+float3(1,0,0)),f.x),
                         lerp(hash3(i+float3(0,1,0)),hash3(i+float3(1,1,0)),f.x),f.y),
                    lerp(lerp(hash3(i+float3(0,0,1)),hash3(i+float3(1,0,1)),f.x),
                         lerp(hash3(i+float3(0,1,1)),hash3(i+1),f.x),f.y), f.z);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                clip(_FractureScale - .0000001);
                float3 p = i.surfacePos * _FractureDensity + _FractureSeed * float3(1.34,2.73,3.91);
                float3 variation = noise3(p * 1.31);
                p += _FractureWarp * (noise3(p*3)-.5 + .32*(noise3(p*10)-.5));

                // Slice a 3D cellular field so edges continue around corners without UV seams.
                float3 cell = floor(p), uv = frac(p);
                float nearest = 10, second = 10;
                [loop] for (int n=0; n<27; ++n)
                {
                    float3 offset = float3(n%3,(n/3)%3,n/9)-1;
                    float3 delta = offset + .1 + .8*hash3(cell+offset) - uv;
                    float d = dot(delta,delta);
                    second = min(second,max(nearest,d));
                    nearest = min(nearest,d);
                }
                float distanceToEdge = (second-nearest) * .5 / _FractureDensity;
                float aa = max(fwidth(distanceToEdge)*.5, .00001);
                float coverage = smoothstep(-.14,.14,variation.x - 1.28*(1-_FractureCoverage)+.14);
                float width = _FractureWidth * (.25 + variation.y) * coverage;
                float core = (1-smoothstep(width-aa,width+aa,distanceToEdge)) * saturate(width/aa);
                float lit = smoothstep(-.18,.18,variation.z - 1.36*(1-_FractureGlowDensity)+.18);
                float halo = exp2(-distanceToEdge/_FractureSpread) * lit * coverage * _FractureGlow;
                // A shadow at the lip keeps the fracture legible on bright glass.
                float lip = _FractureContrast * saturate(width/aa) *
                    (1-smoothstep(1.5*width-aa,2.5*width+aa,distanceToEdge));
                return half4(_FractureTint.rgb * (core*(1+lit*_FractureGlow) + halo*(1-lip)),max(core,lip));
            }
            ENDHLSL
        }
    }
}
