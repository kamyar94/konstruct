Shader "XRE/Passthrough"
{
    Properties
    {
        _BaseMap ("Picture", 2D) = "black" {}
        _Layout ("Layout (0 one picture, 1 top and bottom, 2 side by side)", Float) = 0
        _SwapEyes ("Swap eyes", Float) = 0
        _FlipY ("Flip vertically", Float) = 0
        _Gain ("Gain", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Background" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Passthrough"
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float _Layout;
                float _SwapEyes;
                float _FlipY;
                float _Gain;
            CBUFFER_END

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.uv;
                float eye = 0.0;
                #if defined(UNITY_STEREO_INSTANCING_ENABLED) || defined(UNITY_STEREO_MULTIVIEW_ENABLED)
                    eye = (float)unity_StereoEyeIndex;
                #endif
                if (_SwapEyes > 0.5) eye = 1.0 - eye;
                if (_Layout > 0.5 && _Layout < 1.5)
                {
                    if (_FlipY > 0.5) uv.y = (1.0 - uv.y) * 0.5 + eye * 0.5;
                    else uv.y = uv.y * 0.5 + (1.0 - eye) * 0.5;
                }
                else
                {
                    if (_FlipY > 0.5) uv.y = 1.0 - uv.y;
                    if (_Layout > 1.5) uv.x = uv.x * 0.5 + eye * 0.5;
                }
                half4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv);
                return half4(c.rgb * _Gain, 1.0);
            }
            ENDHLSL
        }
    }
}
