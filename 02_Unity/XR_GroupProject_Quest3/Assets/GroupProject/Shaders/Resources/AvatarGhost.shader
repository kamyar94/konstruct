Shader "XRE/Avatar Ghost"
{
    Properties
    {
        _Tint ("Tint", Color) = (0.8745, 0.9569, 1, 1)
        _Alpha ("Fill opacity", Range(0, 1)) = 0.06
        _RimAlpha ("Rim opacity", Range(0, 1)) = 0.55
        _RimPower ("Rim width", Range(0.5, 8)) = 3
        _OverRimAlpha ("Rim opacity over the learner", Range(0, 1)) = 0.45
        _OverRimPower ("Rim width over the learner", Range(0.5, 8)) = 6
        _RimOver ("Outline over the learner (0 is off)", Float) = 1
        _BaseMap ("Texture (alpha cut only)", 2D) = "white" {}
        _Cutoff ("Alpha cut (0 is off)", Range(0, 1)) = 0
        [HideInInspector] _Cull ("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            float4 _Tint;
            float _Alpha;
            float _RimAlpha;
            float _RimPower;
            float _OverRimAlpha;
            float _OverRimPower;
            float _RimOver;
            float _Cutoff;
        CBUFFER_END

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);

        struct GhostAttributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float2 uv : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct GhostVaryings
        {
            float4 positionCS : SV_POSITION;
            float2 uv : TEXCOORD0;
            float3 positionWS : TEXCOORD1;
            float3 normalWS : TEXCOORD2;
            UNITY_VERTEX_INPUT_INSTANCE_ID
            UNITY_VERTEX_OUTPUT_STEREO
        };

        GhostVaryings GhostVertex(GhostAttributes input)
        {
            GhostVaryings output = (GhostVaryings)0;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_TRANSFER_INSTANCE_ID(input, output);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
            VertexPositionInputs vertexPosition = GetVertexPositionInputs(input.positionOS.xyz);
            output.positionCS = vertexPosition.positionCS;
            output.positionWS = vertexPosition.positionWS;
            output.normalWS = TransformObjectToWorldNormal(input.normalOS);
            output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
            return output;
        }

        void GhostCut(float2 uv)
        {
            if (_Cutoff > 0.0) clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).a - _Cutoff);
        }

        float3 GhostNormal(GhostVaryings input)
        {
            float3 n = input.normalWS;
            return dot(n, n) > 1e-8 ? normalize(n) : float3(0.0, 1.0, 0.0);
        }

        // The fresnel rim of a front face
        float GhostRimTerm(GhostVaryings input, float power)
        {
            float3 V = GetWorldSpaceNormalizeViewDir(input.positionWS);
            return pow(1.0 - saturate(dot(GhostNormal(input), V)), power);
        }
        ENDHLSL

        Pass
        {
            Name "GhostDepth"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            ZWrite On
            ZTest LEqual
            Offset 1, 1
            ColorMask 0
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex GhostVertex
            #pragma fragment DepthFragment
            #pragma multi_compile_instancing

            half4 DepthFragment(GhostVaryings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                GhostCut(input.uv);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "GhostFill"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Offset 1, 1
            Cull Back
            Stencil
            {
                Ref 8
                ReadMask 8
                Comp NotEqual
            }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex GhostVertex
            #pragma fragment FillFragment
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            half4 FillFragment(GhostVaryings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                GhostCut(input.uv);
                float rim = GhostRimTerm(input, _RimPower);
                Light mainLight = GetMainLight();
                float shade = 0.8 + 0.2 * saturate(dot(GhostNormal(input), mainLight.direction));
                float3 color = _Tint.rgb * lerp(shade, 1.0, rim);
                return half4(color, saturate(_Alpha * (1.0 - rim) + _RimAlpha * rim));
            }
            ENDHLSL
        }

        Pass
        {
            Name "GhostRim"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Offset -1, -1
            Cull Back
            Stencil
            {
                Ref 8
                ReadMask 8
                Comp Equal
            }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex GhostVertex
            #pragma fragment RimFragment
            #pragma multi_compile_instancing

            half4 RimFragment(GhostVaryings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                clip(_RimOver - 0.5);
                GhostCut(input.uv);
                float rim = GhostRimTerm(input, _OverRimPower);
                float edge = smoothstep(0.08, 0.6, rim);
                return half4(_Tint.rgb, saturate(_OverRimAlpha * edge));
            }
            ENDHLSL
        }
    }

    FallBack Off
}
