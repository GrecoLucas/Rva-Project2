Shader "Arcane Restoration/Decoration Glow"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }

        Pass
        {
            Blend One One
            Cull Off
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float _CityDuskGlow;

            struct Attributes
            {
                float3 center : POSITION;
                float3 corner : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 corner : TEXCOORD0;
                half3 color : COLOR;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                float3 centerVS = TransformWorldToView(TransformObjectToWorld(input.center));
                centerVS.xy += input.corner.xy * input.corner.z * lerp(.65, 1, _CityDuskGlow);
                output.positionCS = TransformWViewToHClip(centerVS);
                output.corner = input.corner.xy;
                output.color = input.color.rgb;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half falloff = saturate(1 - dot(input.corner, input.corner));
                half glow = falloff * falloff * falloff * lerp(.065h, .48h, _CityDuskGlow);
                return half4(input.color * glow, 0);
            }
            ENDHLSL
        }
    }
}
