Shader "ContractSlayers/Hunter Energy"
{
    Properties
    {
        [NoScaleOffset] _Flow ("Flow mask", 2D) = "gray" {}
        [HDR] _Tint ("Body", Color) = (0.55,0.69,0.84,1)
        [HDR] _Accent ("Blade edge", Color) = (0.95,1,1.15,1)
        _Strength ("Strength", Float) = 1
        _Progress ("Progress", Float) = 0
        _Ribbon ("Blade sweep", Float) = 0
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
                float _Strength, _Progress, _Ribbon;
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
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.uv = input.uv;
                output.alpha = input.color.a;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float time = _Time.y;
                float noise = SAMPLE_TEXTURE2D(_Flow, sampler_Flow, float2(uv.x * 1.7 - time * .65, uv.y * .9 + time * .08)).r;
                if (_Ribbon > .5)
                {
                    float width = smoothstep(.02, .25, uv.y) * (1 - smoothstep(.96, 1.0, uv.y));
                    float edge = exp2(-abs(uv.y - .86 + .07 * (noise - .5)) * 22);
                    float grain = .65 + .35 * sin(uv.x * 29 - uv.y * 16 - time * 13 + noise * 5);
                    float age = input.alpha * input.alpha;
                    half alpha = saturate(width * age * (_Tint.a * .38 + edge * .35 + grain * .11) * _Strength);
                    float cut = smoothstep(.19,.37,edge) * .42 + smoothstep(.56,.72,edge) * .58;
                    half3 rgb = lerp(_Tint.rgb * (.66 + grain * .42), _Accent.rgb, saturate(cut * .92 + grain * .16));
                    return half4(rgb * alpha, alpha);
                }

                float rim = smoothstep(0, .18, uv.y) * (1 - smoothstep(.84, 1.0, uv.y));
                float ends = smoothstep(0, .09, uv.x) * (1 - smoothstep(.91, 1.0, uv.x));
                float ribs = .48 + .52 * sin(uv.x * 40 + noise * 5 - time * 10);
                float core = exp2(-abs(uv.y - .58 + (noise - .5) * .17) * 8);
                float filament = exp2(-abs(uv.y - .81 + (noise - .5) * .055) * 34);
                float progress = saturate(_Progress);
                float lifetime = _Progress < 0 ? 1 : smoothstep(0, .085, progress) * (1 - smoothstep(.32, 1.0, progress));
                float erosion = lerp(1, smoothstep(.26, .65, noise + uv.y * .22), smoothstep(.45, 1, progress));
                half opacity = saturate(rim * ends * lifetime * erosion * _Tint.a * (_Strength * (.42 + .38 * core + ribs * .15)));
                half3 light = lerp(_Tint.rgb * .48, _Tint.rgb + .47 * core + .66 * filament,
                    saturate(core * .86 + ribs * .2 + filament * .6));
                return half4(light * opacity, opacity);
            }
            ENDHLSL
        }
    }
}
