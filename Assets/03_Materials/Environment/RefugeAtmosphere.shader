Shader "Contract Slayers/Environment/Refuge Atmosphere"
{
    Properties
    {
        [HDR] _Color ("Tint", Color) = (.3,.5,.85,.25)
        [HDR] _CoreColor ("Flame Core", Color) = (2,1.1,.3,1)
        [Toggle(_REFUGE_FLAME)] _Flame ("Animated Flame", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Name "Refuge Atmosphere"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma shader_feature_local_fragment _REFUGE_FLAME
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _CoreColor;
                float _Flame;
            CBUFFER_END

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
                float phase : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.phase = dot(GetObjectToWorldMatrix()._m03_m13_m23, float3(.8, 1.7, .59));
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.uv;
                #if defined(_REFUGE_FLAME)
                    float phase = input.phase + _Time.y * 6.5;
                    float center = .50 + .16 * uv.y * sin(uv.y * 8.2 - phase);
                    float tip = .92 + .066 * sin(phase * 1.42);
                    float taper = saturate(1 - uv.y / tip);
                    float width = (.40 + .045 * sin(uv.y * 18 - phase * 1.8)) * taper;
                    float distanceToCenter = abs(uv.x - center);
                    float edge = smoothstep(0, .044, width - distanceToCenter) * smoothstep(0, .17, uv.y);
                    float heat = smoothstep(.13, .48, width - distanceToCenter) * (1 - uv.y);
                    return half4(lerp(_Color.rgb, _CoreColor.rgb, heat), _Color.a * edge);
                #else
                    float feather = smoothstep(0, .34, uv.x) * smoothstep(0, .34, 1 - uv.x);
                    float fade = smoothstep(0, .065, uv.y) * (1 - smoothstep(.37, 1, uv.y));
                    return half4(_Color.rgb, _Color.a * feather * fade);
                #endif
            }
            ENDHLSL
        }
    }
}
