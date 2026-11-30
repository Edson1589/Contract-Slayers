Shader "Contract Slayers/Crypt/Energy"
{
    Properties
    {
        [HDR] _Tint ("Shadow", Color) = (.20,.045,.4,1)
        [HDR] _Core ("Light", Color) = (.77,.34,1.5,1)
        [NoScaleOffset] _CryptPatterns ("Mist and Filaments", 2D) = "gray" {}
        _Fade ("Opacity", Range(0,1)) = 1
        _Progress ("Progress", Range(0,1)) = 0
        _Mode ("Layer", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-10" "RenderType"="Transparent" }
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
                half4 _Tint, _Core;
                half _Fade, _Progress, _Mode;
            CBUFFER_END

            struct Attributes { float3 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half fog : TEXCOORD1; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.fog = ComputeFogFactor(output.positionCS.z);
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                half cross = saturate(1 - abs(2 * uv.y - 1));
                half center = smoothstep(.46, .92, cross);
                half pulse = .62 + .38 * sin(uv.x * 20 - _Time.y * 6 + uv.y * 2);
                half3 pattern = SAMPLE_TEXTURE2D(_CryptPatterns, sampler_CryptPatterns,
                    uv * float2(2, .85) + float2(-_Time.y * .26, _Time.y * .065)).rgb;
                half filaments = smoothstep(.18, .84, pattern.g);
                half opacity = smoothstep(0, .48, cross) * (.46 + .54 * pulse);
                half light = saturate(center * (.64 + filaments * .52));
                if (_Mode > .5 && _Mode < 1.5)
                {
                    opacity = smoothstep(.03, .58, cross) * (.68 + pulse * .32);
                    light = saturate(.18 + center * .66 + .24 * filaments);
                }
                else if (_Mode > 1.5 && _Mode < 2.5)
                {
                    half score = saturate(1 - abs(uv.y * 2 - 1 + sin(uv.x * 24) * .14));
                    opacity = smoothstep(.12, .58, score) * (.62 + .38 * filaments);
                    light = smoothstep(.65, 1, score) * (.34 + .66 * pulse);
                    opacity *= smoothstep(_Progress - .75, _Progress + .08, uv.x + .2);
                }
                else if (_Mode > 2.5 && _Mode < 3.5)
                {
                    half taper = smoothstep(0, .18, uv.x) * smoothstep(1, .40, uv.x);
                    opacity = taper * cross * smoothstep(.23, .78, pattern.r) * (.34 + .66 * filaments);
                    light = center * taper * (.25 + .59 * pulse);
                }
                else if (_Mode > 3.5)
                {
                    opacity = smoothstep(.10, .9, cross) * (.82 + .18 * pulse);
                    light = saturate(.5 + center * .5);
                }
                half3 energy = lerp(_Tint.rgb, _Core.rgb, light);
                return half4(MixFog(energy, input.fog), opacity * _Fade);
            }
            ENDHLSL
        }
    }
}
