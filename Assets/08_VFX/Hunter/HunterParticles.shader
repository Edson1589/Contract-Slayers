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
                    float taper = saturate(1 - abs(shape.y));
                    float edge = saturate(1 - abs(shape.x) / (.14 + taper * .80));
                    color.a *= taper * edge;
                    color.rgb = color.rgb * (1.08 + .82 * edge * taper);
                }
                else if (_Mode < 1.5)
                {
                    float diamond = 1 - smoothstep(.12, .95, abs(shape.x) + abs(shape.y));
                    float halo = saturate(1 - dot(shape, shape));
                    color.a *= max(halo * halo * .35, diamond);
                    color.rgb *= .9 + .8 * diamond;
                }
                else if (_Mode < 2.5)
                {
                    float textureMask = SAMPLE_TEXTURE2D(_Flow, sampler_Flow, input.uv * .88 + .07).r;
                    float density = saturate(1.0 - dot(shape, shape) + (textureMask - .6) * .38);
                    color.a *= density * density;
                    color.rgb *= .65 + .46 * textureMask + .12 * shape.y;
                }
                else
                {
                    color.rgb *= .60 + input.uv.y * .50;
                }
                return half4(color.rgb * color.a, color.a);
            }
            ENDHLSL
        }
    }
}
