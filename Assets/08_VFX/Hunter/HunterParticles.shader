Shader "ContractSlayers/Hunter Particles"
{
    Properties
    {
        [NoScaleOffset] _Flow ("Flow mask", 2D) = "gray" {}
        _Mode ("Spark, mote, dust or chip", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-24" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off
            ZWrite Off
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Flow); SAMPLER(sampler_Flow);
            CBUFFER_START(UnityPerMaterial)
                float _Mode;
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
                float2 shape = input.uv * 2 - 1;
                half4 color = input.color;
                if (_Mode < .5)
                {
                    float taper = 1 - smoothstep(.06, 1, abs(shape.y));
                    float edge = 1 - smoothstep(.10, .37 + taper * .46, abs(shape.x));
                    float core = edge * edge * taper;
                    color.a *= taper * edge;
                    color.rgb = lerp(color.rgb * .72, color.rgb * 1.55 + half3(.62, .37, .15), core * .84);
                }
                else if (_Mode < 1.5)
                {
                    float ember = 1 - smoothstep(.17, .80, abs(shape.x + .24 * shape.y) + abs(shape.y) * .82);
                    float halo = 1 - smoothstep(.1, 1, dot(shape, shape));
                    color.a *= max(halo * halo * .26, ember);
                    color.rgb = lerp(color.rgb * .70, color.rgb * 1.42 + half3(.36, .25, .16), ember * .80);
                }
                else if (_Mode < 2.5)
                {
                    half2 grain = SAMPLE_TEXTURE2D(_Flow, sampler_Flow, input.uv * .88 + .07).rg;
                    float density = saturate(1 - dot(shape, shape) + (grain.r - .58) * .48);
                    color.a *= density * density * (.65 + .35 * grain.g);
                    color.rgb *= .54 + .42 * grain.r + .12 * shape.y;
                }
                else
                {
                    color.rgb *= .48 + smoothstep(.22, .88, input.uv.y) * .69;
                }
                return half4(color.rgb * color.a, color.a);
            }
            ENDHLSL
        }
    }
}
