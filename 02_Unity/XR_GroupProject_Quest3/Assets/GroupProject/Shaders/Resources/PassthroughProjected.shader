Shader "XRE/PassthroughProjected"
{
    Properties
    {
        _PicY ("Brightness", 2D) = "black" {}
        _PicU ("Colour U", 2D) = "gray" {}
        _PicV ("Colour V", 2D) = "gray" {}
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Background" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Passthrough"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            float4x4 _WorldToCam0;
            float4x4 _WorldToCam1;
            float4 _Lens0;
            float4 _Lens1;
            float4 _Valid0;
            float4 _Valid1;
            float4 _PicSize;
            float4 _EyeCamera;
            float4 _Colour;             // gain for red, green, blue
            float4 _UVShift;            // colour balance, edge softness
            float _DepthScale;

            TEXTURE2D(_PicY);
            SAMPLER(sampler_PicY);
            TEXTURE2D(_PicU);
            TEXTURE2D(_PicV);

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 ws = TransformObjectToWorld(input.positionOS.xyz);
                float4 cs = TransformWorldToHClip(ws);
                #if UNITY_REVERSED_Z
                    cs.z = _DepthScale;
                #else
                    cs.z = cs.w - 2.0 * _DepthScale;
                #endif
                output.positionCS = cs;
                output.positionWS = ws;
                return output;
            }

            // Where camera k saw the point
            float Look(float3 ws, float4x4 worldToCam, float4 lens, float4 valid, float k, out float2 uv)
            {
                float3 p = mul(worldToCam, float4(ws, 1.0)).xyz;
                uv = float2(0.0, 0.0);
                if (p.z < 0.02) return -1.0;
                float2 n = p.xy / p.z;
                float rho = length(n);
                float theta = atan(rho);
                float2 a = rho > 1e-6 ? n * (theta / rho) : n;          // angle times direction
                float inside = min(min(valid.x + a.x, valid.y - a.x), min(valid.z + a.y, valid.w - a.y));
                float2 px = lens.xy * n + lens.zw;
                inside = min(inside, min(min(px.x, _PicSize.x - px.x), min(px.y, _PicSize.y - px.y)) / lens.x);
                px.y = clamp(px.y, 1.0, _PicSize.y - 1.0) + k * _PicSize.y;
                uv = (px + 0.5) / float2(_PicSize.x, _PicSize.z);
                return inside;
            }

            half3 Colour(float2 uv)
            {
                float y = SAMPLE_TEXTURE2D(_PicY, sampler_PicY, uv).r;
                float u = SAMPLE_TEXTURE2D(_PicU, sampler_PicY, uv).r - 0.5 - _UVShift.x;
                float v = SAMPLE_TEXTURE2D(_PicV, sampler_PicY, uv).r - 0.5 - _UVShift.y;
                float l = 1.164 * (y - 0.0627);
                float3 rgb = float3(l + 1.596 * v, l - 0.391 * u - 0.813 * v, l + 2.018 * u);
                rgb = saturate(rgb * _Colour.rgb);
                #if !defined(UNITY_COLORSPACE_GAMMA)
                    rgb = SRGBToLinear(rgb);
                #endif
                return (half3)rgb;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float eye = 0.0;
                #if defined(UNITY_STEREO_INSTANCING_ENABLED) || defined(UNITY_STEREO_MULTIVIEW_ENABLED)
                    eye = (float)unity_StereoEyeIndex;
                #endif
                float own = eye < 0.5 ? _EyeCamera.x : _EyeCamera.y;
                float2 uv0, uv1;
                float in0 = Look(input.positionWS, _WorldToCam0, _Lens0, _Valid0, 0.0, uv0);
                float in1 = Look(input.positionWS, _WorldToCam1, _Lens1, _Valid1, 1.0, uv1);
                float soft = max(_UVShift.z, 1e-4);
                float w0 = saturate(in0 / soft), w1 = saturate(in1 / soft);
                float wOwn = own < 0.5 ? w0 : w1;
                float wOther = own < 0.5 ? w1 : w0;
                float2 uvOwn = own < 0.5 ? uv0 : uv1;
                float2 uvOther = own < 0.5 ? uv1 : uv0;
                half3 c = half3(_Colour.www);
                if (wOther > 0.0 && wOwn < 1.0) c = lerp(c, Colour(uvOther), (half)wOther);
                if (wOwn > 0.0) c = lerp(c, Colour(uvOwn), (half)wOwn);
                return half4(c, 1.0);
            }
            ENDHLSL
        }
    }
}
