Shader "Hidden/Kinetic Rush/Push Pull Highlight"
{
    Properties { _KineticHighlight ("Highlight", Color) = (0,0,0,0) }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Blend One One
        ColorMask RGB
        ZWrite Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _KineticHighlight;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            UNITY_VERTEX_OUTPUT_STEREO
        };

        Varyings Vert(Attributes input)
        {
            Varyings output;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
            output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
            return output;
        }

        half4 Frag(Varyings input) : SV_Target { return _KineticHighlight; }
        ENDHLSL

        // Match visible depth to respect holes in alpha-tested meshes.
        Pass
        {
            ZTest Equal
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            ENDHLSL
        }
        // Transparent surfaces usually do not write depth.
        Pass
        {
            ZTest LEqual
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            ENDHLSL
        }
    }
}
