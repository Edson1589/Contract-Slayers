Shader "ContractSlayers/Monolith Refraction"
{
    Properties
    {
        [HideInInspector] _Tint ("Tint", Color) = (1,1,1,1)
        _Control ("Opacity and strength", Vector) = (.6,1,1,360)
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-15" "RenderType"="Transparent" }

        Pass
        {
            Name "Refract opaque scene"
            Cull Back
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Control;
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
                float2 uv = input.uv;
                float warp = uv.y * 37.0 - _Time.y * 17.0;
                float side = uv.x * TWO_PI;
                float2 displacement = float2(sin(warp + side * 4.0), cos(warp * .79 - side * 6.0));
                float envelope = smoothstep(0.0,.090,uv.y) * (1.0 - smoothstep(.91,1.0,uv.y));
                float2 screen = GetNormalizedScreenSpaceUV(input.positionCS);
                float2 refracted = saturate(screen + displacement * .0032 * _Control.y * envelope);
                return half4(SampleSceneColor(refracted), envelope * _Control.x * .56);
            }
            ENDHLSL
        }
    }
}
