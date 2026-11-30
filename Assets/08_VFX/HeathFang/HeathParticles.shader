Shader "ContractSlayers/Heath Particles"
{
    Properties
    {
        _Surface ("Fragment, dust, trail or spark", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-3" "RenderType"="Transparent" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Surface;
            CBUFFER_END

            struct Attributes { float3 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.color = input.color;
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv * 2 - 1;
                float wave = sin(uv.x * 12 + uv.y * 9 + 2 * cos(uv.y * 17));
                half4 color = input.color;
                if (_Surface < .5)
                {
                    color.rgb *= lerp(.55, 1.2, saturate(input.uv.y + wave * .12));
                }
                else if (_Surface < 1.5)
                {
                    float cloud = dot(uv, uv) + .11 * wave;
                    color.a *= pow(saturate(1 - cloud), 2);
                    color.rgb *= .83 + .16 * wave;
                }
                else if (_Surface < 2.5)
                {
                    float streak = saturate(1 - abs(uv.y));
                    color.a *= streak * streak;
                    color.rgb *= .63 + .69 * pow(streak, 6);
                }
                else
                {
                    float diamond = abs(uv.x) + abs(uv.y);
                    color.a *= 1 - smoothstep(.16, 1, diamond);
                    color.rgb *= 1 + pow(saturate(1 - diamond), 4);
                }
                return color;
            }
            ENDHLSL
        }
    }
}
