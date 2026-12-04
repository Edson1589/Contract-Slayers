Shader "Contract Slayers/Environment/Layered Sky"
{
    Properties
    {
        _Zenith ("Zenith", Color) = (0.055, 0.074, 0.10, 1)
        _Horizon ("Horizon", Color) = (0.31, 0.25, 0.24, 1)
        _Ground ("Ground", Color) = (0.075, 0.082, 0.10, 1)
        _CloudTint ("Cloud Tint", Color) = (0.095, 0.10, 0.13, 1)
        _CloudCover ("Cloud Cover", Range(0, 1)) = 0.59
        _GlowDirection ("Horizon Light Direction", Vector) = (0.18, 0.12, 1, 0)
        [HDR] _GlowColor ("Horizon Light", Color) = (0.32, 0.14, 0.055, 1)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex SkyVertex
            #pragma fragment SkyFragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "EnvironmentSurface.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Zenith;
                half4 _Horizon;
                half4 _Ground;
                half4 _CloudTint;
                half4 _GlowColor;
                float4 _GlowDirection;
                half _CloudCover;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 direction : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings SkyVertex(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.direction = input.positionOS;
                return output;
            }

            half4 SkyFragment(Varyings input) : SV_Target
            {
                float3 direction = normalize(input.direction);
                float elevation = direction.y;
                half3 sky = lerp(_Horizon.rgb, _Zenith.rgb, smoothstep(-0.02, 0.66, elevation));
                sky = lerp(sky, _Ground.rgb, smoothstep(0.0, 0.31, -elevation));

                float3 cloudPosition = direction * float3(6.0, 15.0, 6.0);
                float ridges = EnvironmentNoise(cloudPosition) + EnvironmentNoise(cloudPosition * 2.3) * 0.32;
                float clouds = smoothstep(1.0 - _CloudCover, 1.23 - _CloudCover, ridges);
                clouds *= smoothstep(-0.045, 0.12, elevation) * (1.0 - smoothstep(0.66, 0.98, elevation));
                sky = lerp(sky, _CloudTint.rgb, clouds * 0.78);

                float glow = pow(saturate(dot(direction, normalize(_GlowDirection.xyz))), 9.0);
                return half4(sky + _GlowColor.rgb * glow * (1.0 - clouds * 0.45), 1.0);
            }
            ENDHLSL
        }
    }
}
