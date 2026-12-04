Shader "ContractSlayers/Ash/Sword Fire"
{
    Properties
    {
        [NoScaleOffset] _FlowNoise ("Ash flow", 2D) = "gray" {}
        [HDR] _CinderColor ("Crimson tips", Color) = (.69, .035, .008, 1)
        [HDR] _FlameColor ("Orange tongues", Color) = (1.65, .295, .032, 1)
        [HDR] _CoreColor ("Incandescent edge", Color) = (2.4, .96, .215, 1)
        _Intensity ("Heat", Range(0, 1)) = .64
        _Motion ("Flame motion", Range(0, 1)) = 1
        _Parry ("Parry accent", Range(0, 1)) = 0
        [HideInInspector] _BladeAxis ("Blade axis in mesh space", Vector) = (0, 1, 0, 0)
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_FlowNoise);
            SAMPLER(sampler_FlowNoise);
            CBUFFER_START(UnityPerMaterial)
                half4 _CinderColor, _FlameColor, _CoreColor;
                float4 _BladeAxis;
                float _Intensity, _Motion, _Parry;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 variation : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half2 variation : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                const float pace = _Time.y * lerp(.45, 1, _Motion);
                float ripple = sin(input.uv.y * 24 - pace * 8 + input.variation.r * 6);
                float reach = lerp(.65, .91, _Intensity) + ripple * .09 * _Motion;
                reach *= lerp(.87, 1, _Motion) - _Parry * .12;
                float3 radial = input.positionOS - _BladeAxis.xyz * dot(input.positionOS, _BladeAxis.xyz);
                input.positionOS += radial * (reach - 1) * input.uv.x;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.uv = input.uv;
                output.variation = input.variation.rg;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float u = input.uv.x;
                float v = input.uv.y;
                float t = _Time.y * lerp(.45, 1, _Motion);
                float2 scroll = float2(u * .72 + input.variation.x, v * 3.3 - t * .97);
                half3 flow = SAMPLE_TEXTURE2D(_FlowNoise, sampler_FlowNoise, scroll).rgb;
                half detail = SAMPLE_TEXTURE2D(_FlowNoise, sampler_FlowNoise,
                    scroll * float2(2.2, 1.7) + float2(flow.g * .47, -t * .63)).g;

                float tongues = saturate(.51 + (flow.r - .5) * .85 + (detail - .5) * .36 + (input.variation.y - .64) * .25);
                float taper = smoothstep(0, .115, v) * (1 - smoothstep(.88, 1, v));
                float edge = 1 - smoothstep(tongues - .10, tongues + .17, u);
                float burn = lerp(.40, .77, detail) * edge + (1 - smoothstep(0, .15, u)) * .22;
                float alpha = saturate(burn * taper * lerp(.53, 1, _Intensity) * (1 - .30 * _Parry));

                float hot = pow(saturate(1 - u), 3);
                float filament = hot * smoothstep(.39, .72, flow.b * .44 + detail * .56);
                float heatBand = smoothstep(.20, .35, hot) * .38 + smoothstep(.61, .75, hot) * .34;
                half3 color = lerp(_CinderColor.rgb, _FlameColor.rgb, heatBand + edge * .26);
                color = lerp(color, _CoreColor.rgb, saturate(filament * 1.35));
                color = lerp(color, half3(.16, .99, 1.42), _Parry * hot * .72);
                return half4(color * lerp(.72, 1.16, _Intensity) * alpha, alpha);
            }
            ENDHLSL
        }
    }
}
