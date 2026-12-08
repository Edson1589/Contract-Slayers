Shader "ContractSlayers/Hunter Energy"
{
    Properties
    {
        [NoScaleOffset] _Flow ("Flow mask", 2D) = "gray" {}
        [HDR] _Tint ("Ember body", Color) = (0.85,0.17,0.035,1)
        [HDR] _Accent ("Hot core", Color) = (1.8,0.85,0.28,1)
        _Strength ("Strength", Float) = 1
        _Progress ("Progress", Float) = 0
        _Ribbon ("Blade sweep", Float) = 0
        _Flame ("Flame erosion", Range(0,1)) = 0.7
        _Motion ("Flow motion", Range(0,1)) = 1
        _Rise ("Flame height", Range(0,1)) = 0
        [HideInInspector] _Seed ("Flow seed", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-23" "RenderType"="Transparent" }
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
                half4 _Tint, _Accent;
                float _Strength, _Progress, _Ribbon, _Flame, _Motion, _Rise, _Seed;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half alpha : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                if (_Rise > 0)
                {
                    float along = saturate(sin(PI * input.uv.x));
                    float flutter = .84 + .16 * sin(input.uv.x * 26 + _Seed - _Time.y * _Motion * 12);
                    float collapse = 1 - smoothstep(.45, 1, _Progress);
                    float lift = _Rise * smoothstep(.13, .94, input.uv.y) * lerp(.19, 1, along) * flutter * collapse;
                    input.positionOS += float3(0, lift, -lift * .40);
                }
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.uv = input.uv;
                output.alpha = input.color.a;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float time = _Time.y * _Motion;
                float2 scroll = uv * float2(2.15, .95) + float2(_Seed - time * .93, -time * .28);
                half3 flow = SAMPLE_TEXTURE2D(_Flow, sampler_Flow, scroll).rgb;
                half detail = SAMPLE_TEXTURE2D(_Flow, sampler_Flow,
                    scroll * float2(2.35, 1.7) + float2(flow.g * .48, -time * .46)).g;
                float fuel = dot(flow, float3(.44, .26, .08)) + detail * .22;
                float heat = smoothstep(.26, .74, fuel);
                if (_Ribbon > .5)
                {
                    float tongue = clamp(.73 + (flow.r - .48) * .57 + (detail - .5) * .28, .40, .98);
                    float shape = smoothstep(.015, .17, uv.y) * (1 - smoothstep(tongue - .13, tongue + .05, uv.y));
                    float charredEdge = 1 - smoothstep(.40, .89, uv.y);
                    float filament = exp2(-abs(uv.y - .49 + (flow.g - .5) * .14) * 14);
                    float grains = smoothstep(.35, .63, fuel + .15 * charredEdge);
                    half opacity = saturate(shape * input.alpha * input.alpha * _Tint.a *
                        (.34 + .35 * grains + .31 * filament) * _Strength);
                    half3 rgb = lerp(_Tint.rgb * (.48 + .57 * heat), _Accent.rgb,
                        saturate(filament * .74 + grains * charredEdge * .44));
                    return half4(rgb * opacity, opacity);
                }

                float tips = lerp(.95, .54 + .41 * flow.r + .12 * detail, _Flame);
                float rim = smoothstep(0, .14, uv.y) * (1 - smoothstep(tips - .14, tips + .02, uv.y));
                float ends = smoothstep(0, .09, uv.x) * (1 - smoothstep(.91, 1.0, uv.x));
                float core = exp2(-abs(uv.y - .38 + (flow.g - .5) * .19) * 9);
                float lick = smoothstep(.24, .66, fuel + (1 - uv.y) * .17);
                float progress = saturate(_Progress);
                float lifetime = _Progress < 0 ? 1 : smoothstep(0, .075, progress) * (1 - smoothstep(.24, 1, progress));
                float erosion = lerp(1, smoothstep(.25, .70, fuel + .13 * core), smoothstep(.35, 1, progress));
                half opacity = saturate(rim * ends * lifetime * erosion * _Tint.a *
                    (_Strength * (.38 + .38 * core + .24 * lick)));
                half3 light = lerp(_Tint.rgb * (.48 + .58 * heat), _Accent.rgb,
                    saturate(core * .69 + lick * .37) * (1 - .50 * progress));
                return half4(light * opacity, opacity);
            }
            ENDHLSL
        }
    }
}
