Shader "Contract Slayers/Crypt/Particles"
{
    Properties
    {
        _Mode ("Shape", Float) = 0
        [NoScaleOffset] _CryptPatterns ("Smoke Mask", 2D) = "gray" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+8" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_CryptPatterns);
            SAMPLER(sampler_CryptPatterns);
            CBUFFER_START(UnityPerMaterial)
                half _Mode;
            CBUFFER_END

            struct Attributes { float3 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; half fog : TEXCOORD1; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.uv = input.uv;
                output.color = input.color;
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.uv * 2 - 1;
                half radius = dot(p,p);
                half twist = .56 + .44 * sin(p.x * 7 + p.y * 5 + cos(p.y * 9 - _Time.y * .8));
                half alpha = smoothstep(1, .10, radius);
                half brightness = .72 + smoothstep(.52, .04, radius) * 1.1;
                if (_Mode > .5 && _Mode < 1.5)
                {
                    alpha = smoothstep(.95, .11, radius) * (.58 + twist * .42);
                    brightness = .82 + smoothstep(.23, .005, radius) * 1.55;
                }
                else if (_Mode > 1.5 && _Mode < 2.5)
                {
                    alpha = 1;
                    brightness = .68 + .49 * saturate(input.uv.y) + .17 * sin(input.uv.x * 22);
                }
                else if (_Mode > 2.5)
                {
                    half cross = 1 - abs(p.y);
                    alpha = smoothstep(.04, .62, cross) * (.74 + .26 * sin(p.x * 18 - _Time.y * 8));
                    brightness = .82 + smoothstep(.50, 1, cross) * 1.45;
                }
                else
                {
                    half grain = SAMPLE_TEXTURE2D(_CryptPatterns, sampler_CryptPatterns,
                        input.uv * .79 + float2(_Time.y * .041, -_Time.y * .096)).r;
                    alpha *= smoothstep(.18, .75, grain) * (.78 + .22 * twist);
                    brightness = .8 + .55 * grain;
                }
                return half4(MixFog(input.color.rgb * brightness, input.fog), input.color.a * alpha);
            }
            ENDHLSL
        }
    }
}
