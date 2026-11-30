Shader "ContractSlayers/Heath Flow"
{
    Properties
    {
        [HDR] _Tint ("Energy", Color) = (.14, .88, .37, 1)
        [HDR] _Core ("Edge light", Color) = (.88, 1.18, .38, 1)
        _Fade ("Opacity", Range(0, 1)) = 1
        _Progress ("Lifetime", Range(0, 1)) = 0
        _Phase ("Flow phase", Float) = 0
        _Surface ("Ribbon, wave, fissure, eye, aura", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-8" "RenderType"="Transparent" }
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
                half4 _Tint, _Core;
                float _Fade, _Progress, _Phase, _Surface;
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
                float across = abs(2 * uv.y - 1);
                float edge = 1 - smoothstep(.45, .99, across);
                float grain = sin(uv.x * 83 + 1.7 * sin(uv.x * 28 + uv.y * 7) - _Phase * 2.6);
                float flow = .5 + .5 * sin(uv.x * 25 - _Phase * 5 + grain * .8);
                float crest = (1 - smoothstep(.15, .53, across)) * lerp(.36, 1, flow);
                float ends = smoothstep(0, .13, uv.x) * (1 - smoothstep(.84, 1, uv.x));
                float alpha = edge * ends;
                half3 color = lerp(_Tint.rgb, _Core.rgb, crest);

                if (_Surface < .5)
                {
                    float front = lerp(.24, 1.14, smoothstep(0, .55, _Progress));
                    float back = lerp(-.2, .74, smoothstep(.24, 1, _Progress));
                    alpha *= smoothstep(back, back + .18, uv.x) * (1 - smoothstep(front - .15, front, uv.x));
                }
                else if (_Surface < 1.5)
                {
                    alpha = edge * lerp(.34, 1, flow) * lerp(.77, 1, grain * .5 + .5);
                }
                else if (_Surface < 2.5)
                {
                    float split = abs(2 * uv.y - 1 + grain * .22);
                    float root = (1 - smoothstep(.78, 1, uv.x)) * (1 - smoothstep(.6, 1, split));
                    float vein = (1 - smoothstep(.085, .32, split)) * (flow * .75 + .25);
                    color = lerp(half3(.045, .031, .021), lerp(_Tint.rgb, _Core.rgb, flow * .62), vein);
                    alpha = root * lerp(.75, 1, vein);
                }
                else if (_Surface < 3.5)
                {
                    float pupil = pow(saturate(1 - length((uv - .5) * float2(1.65, 2.3))), 3);
                    color = lerp(_Tint.rgb, _Core.rgb, pupil);
                    alpha = smoothstep(0, .33, pupil) * (.72 + .28 * flow);
                }
                else
                {
                    float pulse = smoothstep(.2, .98, flow);
                    alpha *= lerp(.24, 1, pulse);
                    color = lerp(_Tint.rgb, _Core.rgb, pulse * (1 - across));
                }
                return half4(color, saturate(alpha * _Fade * _Tint.a));
            }
            ENDHLSL
        }
    }
}
