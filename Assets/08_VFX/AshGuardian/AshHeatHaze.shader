Shader "ContractSlayers/Ash Heat Haze"
{
    Properties
    {
        [NoScaleOffset] _FlowNoise ("Flow noise", 2D) = "gray" {}
        _Fade ("Envelope", Range(0, 1)) = 1
        _PhaseSeed ("Phase offset", Float) = 0
        _Warp ("Refraction", Range(0, .012)) = .005
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-15" "RenderType"="Transparent" }
        Pass
        {
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            TEXTURE2D(_FlowNoise);
            SAMPLER(sampler_FlowNoise);
            CBUFFER_START(UnityPerMaterial)
                float _Fade, _PhaseSeed, _Warp;
            CBUFFER_END

            struct Attributes { float3 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 flow = SAMPLE_TEXTURE2D(_FlowNoise, sampler_FlowNoise,
                    input.uv * float2(2.6, 1.5) + float2(_PhaseSeed, -_Time.y * .82)).rg;
                float veil = smoothstep(0, .19, input.uv.y) * (1 - smoothstep(.61, 1, input.uv.y));
                float2 offset = (flow - .5) * float2(1, .63) * _Warp * veil * _Fade;
                float2 screen = GetNormalizedScreenSpaceUV(input.positionCS);
                return half4(SampleSceneColor(screen + offset), veil * _Fade * .48);
            }
            ENDHLSL
        }
    }
}
