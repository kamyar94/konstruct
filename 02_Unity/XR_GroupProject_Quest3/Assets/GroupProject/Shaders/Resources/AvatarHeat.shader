Shader "XRE/Avatar Heat"
{
    Properties
    {
        _BaseMap ("Texture", 2D) = "white" {}
        [Normal] _BumpMap ("Normal map", 2D) = "bump" {}
        _BumpScale ("Normal strength", Float) = 0.7
        _Cutoff ("Alpha cut (0 is off)", Range(0, 1)) = 0
        _HeatAmount ("Heat amount", Range(0, 1)) = 1
        _HeatFloor ("Lowest heat shown", Range(0, 1)) = 0
        _HeatUniform ("One heat for the whole part (below 0 per vertex)", Float) = -1
        _Detail ("Texture detail kept", Range(0, 1)) = 0.15
        _Rim ("Rim", Range(0, 1)) = 0.25
        _Glow ("Glow", Range(0, 1)) = 0.14
        _RampResting ("Ramp resting (sRGB)", Vector) = (0.2314, 0.2902, 0.3882, 1)
        _RampSafe ("Ramp safe (sRGB)", Vector) = (0.2471, 0.8118, 0.5569, 1)
        _RampCaution ("Ramp caution (sRGB)", Vector) = (0.9608, 0.7255, 0.2588, 1)
        _RampHigh ("Ramp high (sRGB)", Vector) = (1, 0.4196, 0.4196, 1)
        _RampHold ("Ramp: each stop held flat this far either side", Range(0, 0.15)) = 0.06
        [HideInInspector] _Heat0 ("Heat 0", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Heat1 ("Heat 1", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Heat2 ("Heat 2", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Heat3 ("Heat 3", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Heat4 ("Heat 4", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Heat5 ("Heat 5", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Heat6 ("Heat 6", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Heat7 ("Heat 7", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Cull ("Cull", Float) = 2
        [HideInInspector] _HeatStencil ("Stencil bit of the mirror figure", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        LOD 200

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            float _BumpScale;
            float _Cutoff;
            float _HeatAmount;
            float _HeatFloor;
            float _HeatUniform;
            float _Detail;
            float _Rim;
            float _Glow;
            float4 _RampResting;
            float4 _RampSafe;
            float4 _RampCaution;
            float4 _RampHigh;
            float _RampHold;
            float4 _Heat0;
            float4 _Heat1;
            float4 _Heat2;
            float4 _Heat3;
            float4 _Heat4;
            float4 _Heat5;
            float4 _Heat6;
            float4 _Heat7;
        CBUFFER_END

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap);
        SAMPLER(sampler_BumpMap);

        float4 HeatVector(float v)
        {
            float4 h = _Heat0;
            h = v > 0.5 ? _Heat1 : h;
            h = v > 1.5 ? _Heat2 : h;
            h = v > 2.5 ? _Heat3 : h;
            h = v > 3.5 ? _Heat4 : h;
            h = v > 4.5 ? _Heat5 : h;
            h = v > 5.5 ? _Heat6 : h;
            h = v > 6.5 ? _Heat7 : h;
            return h;
        }

        float RegionHeat(float region)
        {
            float i = floor(region + 0.5);
            float v = floor((i + 0.5) * 0.25);
            float c = i - 4.0 * v;
            float4 pick = float4(c < 0.5 ? 1.0 : 0.0, abs(c - 1.0) < 0.5 ? 1.0 : 0.0, abs(c - 2.0) < 0.5 ? 1.0 : 0.0, c > 2.5 ? 1.0 : 0.0);
            return dot(HeatVector(v), pick);
        }

        float VertexHeat(float4 regions, float4 weights)
        {
            if (_HeatUniform >= 0.0) return _HeatUniform;
            return weights.x * RegionHeat(regions.x) + weights.y * RegionHeat(regions.y)
                 + weights.z * RegionHeat(regions.z) + weights.w * RegionHeat(regions.w);
        }

        float3 SrgbToLinear(float3 c)
        {
        #if defined(UNITY_COLORSPACE_GAMMA)
            return c;
        #else
            float3 low = c / 12.92;
            float3 high = pow(max((c + 0.055) / 1.055, 0.0), 2.4);
            return lerp(low, high, step(0.04045, c));
        #endif
        }

        // The ramp at heat h, blended in sRGB, returned in the working colour space
        float3 HeatColor(float h)
        {
            h = saturate(h);
            float third = 1.0 / 3.0;
            float hold = min(_RampHold, third / 2.0 - 1e-3);
            float span = third - 2.0 * hold;
            float3 c = lerp(_RampResting.rgb, _RampSafe.rgb, saturate(h / (third - hold)));
            c = lerp(c, _RampCaution.rgb, saturate((h - third - hold) / span));
            c = lerp(c, _RampHigh.rgb, saturate((h - 2.0 * third - hold) / span));
            return SrgbToLinear(c);
        }

        void AlphaCut(float2 uv)
        {
            if (_Cutoff > 0.0) clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).a - _Cutoff);
        }
        ENDHLSL

        Pass
        {
            Name "HeatForward"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            ZTest LEqual
            Cull [_Cull]
            Stencil
            {
                Ref [_HeatStencil]
                WriteMask [_HeatStencil]
                Comp Always
                Pass Replace
            }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex HeatVertex
            #pragma fragment HeatFragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
                float4 regions : TEXCOORD2;
                float4 weights : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float4 tangentWS : TEXCOORD3;
                float heat : TEXCOORD4;
                float fogFactor : TEXCOORD5;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings HeatVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                VertexPositionInputs vertexPosition = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs vertexNormal = GetVertexNormalInputs(input.normalOS, input.tangentOS);
                output.positionCS = vertexPosition.positionCS;
                output.positionWS = vertexPosition.positionWS;
                output.normalWS = vertexNormal.normalWS;
                output.tangentWS = float4(vertexNormal.tangentWS, input.tangentOS.w * GetOddNegativeScale());
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.heat = VertexHeat(input.regions, input.weights);
                output.fogFactor = ComputeFogFactor(vertexPosition.positionCS.z);
                return output;
            }

            half4 HeatFragment(Varyings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                if (_Cutoff > 0.0) clip(tex.a - _Cutoff);

                float faceSign = IS_FRONT_VFACE(face, 1.0, -1.0);
                float3 n = normalize(input.normalWS) * faceSign;
                float3 t = input.tangentWS.xyz;
                t = dot(t, t) > 1e-8 ? normalize(t) : float3(1.0, 0.0, 0.0);
                float3 b = cross(n, t) * input.tangentWS.w;
                float3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv), _BumpScale);
                float3 N = normalize(normalTS.x * t + normalTS.y * b + normalTS.z * n);
                float3 V = GetWorldSpaceNormalizeViewDir(input.positionWS);

                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                float shadow = mainLight.shadowAttenuation * mainLight.distanceAttenuation;
                float wrap = saturate((dot(N, mainLight.direction) + 0.25) / 1.25);
                float3 lighting = SampleSH(N) + mainLight.color * (wrap * shadow);
                float3 halfDir = normalize(mainLight.direction + V);
                float3 specular = mainLight.color * (pow(saturate(dot(N, halfDir)), 48.0) * 0.1 * shadow);
            #if defined(_ADDITIONAL_LIGHTS)
                uint lights = (uint)GetAdditionalLightsCount();
                for (uint li = 0u; li < lights; ++li)
                {
                    Light lamp = GetAdditionalLight(li, input.positionWS);
                    lighting += lamp.color * (saturate(dot(N, lamp.direction)) * lamp.distanceAttenuation * lamp.shadowAttenuation);
                }
            #endif

                float heat = saturate(input.heat);
                float3 heatColor = HeatColor(heat);
                float mask = _HeatFloor > 0.0 ? smoothstep(_HeatFloor - 0.06, _HeatFloor + 0.06, heat) : 1.0;
                float k = saturate(_HeatAmount) * mask;
                float luminance = dot(tex.rgb, float3(0.2126, 0.7152, 0.0722));
                float detail = 1.0 + _Detail * (2.0 * sqrt(saturate(luminance)) - 1.0);

                float3 albedo = lerp(tex.rgb, heatColor * detail, k);
                float3 color = albedo * lighting + specular * (1.0 - k);
                float rim = pow(1.0 - saturate(dot(n, V)), 3.0);
                float3 rimColor = heatColor + (1.0 - heatColor) * 0.3;
                color += (rimColor * (rim * _Rim) + heatColor * (_Glow * (0.3 + 0.7 * heat))) * k;
                float peak = max(color.r, max(color.g, color.b));
                color = lerp(color, color / max(peak, 1.0), k);
                color = MixFog(color, input.fogFactor);
                return half4(color, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowVertex
            #pragma fragment ShadowFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct ShadowAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct ShadowVaryings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            ShadowVaryings ShadowVertex(ShadowAttributes input)
            {
                ShadowVaryings output = (ShadowVaryings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirectionWS = normalize(_LightPosition - positionWS);
            #else
                float3 lightDirectionWS = _LightDirection;
            #endif
                output.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS)));
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half4 ShadowFragment(ShadowVaryings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                AlphaCut(input.uv);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthVertex
            #pragma fragment DepthFragment
            #pragma multi_compile_instancing

            struct DepthAttributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct DepthVaryings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            DepthVaryings DepthVertex(DepthAttributes input)
            {
                DepthVaryings output = (DepthVaryings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half DepthFragment(DepthVaryings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                AlphaCut(input.uv);
                return input.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex NormalsVertex
            #pragma fragment NormalsFragment
            #pragma multi_compile_instancing

            struct NormalsAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct NormalsVaryings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            NormalsVaryings NormalsVertex(NormalsAttributes input)
            {
                NormalsVaryings output = (NormalsVaryings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half4 NormalsFragment(NormalsVaryings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                AlphaCut(input.uv);
                return half4(normalize(input.normalWS), 0.0);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
