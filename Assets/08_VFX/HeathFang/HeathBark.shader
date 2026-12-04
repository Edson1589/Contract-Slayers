Shader "ContractSlayers/Heath Bark"
{
    Properties
    {
        _BaseColor ("Bark", Color) = (.22, .16, .07, 1)
        _TipColor ("Moss", Color) = (.38, .55, .15, 1)
        [NoScaleOffset] _BaseMap ("Coat atlas", 2D) = "white" {}
        _Coat ("Textured coat", Range(0, 1)) = 0
        [HDR] _Tint ("Sap light", Color) = (.23, .86, .28, 1)
        _Reveal ("Growth", Range(0, 1.2)) = 1.2
        _Fade ("Dissolve", Range(0, 1)) = 1
        _Phase ("Sap phase", Float) = 0
        _Energy ("Sap intensity", Range(0, 2)) = .35
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest" "RenderType"="TransparentCutout" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _TipColor, _Tint;
            float _Coat, _Reveal, _Fade, _Phase, _Energy;
        CBUFFER_END

        float BarkCells(float2 uv)
        {
            return frac(sin(dot(floor(uv * float2(57, 29)), float2(36.9, 71.3))) * 43758.55);
        }

        float ClipBark(float2 uv, float cells)
        {
            float lip = _Reveal - uv.x - (cells - .5) * .095;
            clip(min(lip, _Fade - max(.0001, cells)));
            return lip;
        }
        ENDHLSL

        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half3 coatMask : COLOR;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 normalWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                half3 coatMask : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                output.coatMask = input.coatMask;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float cells = BarkCells(uv);
                float lip = ClipBark(uv, cells);
                float longitudinal = sin(uv.y * 19 + 1.4 * sin(uv.x * 12 + uv.y * 5));
                longitudinal += .29 * sin(uv.y * 53 - uv.x * 7 + cells * .71);
                float grain = smoothstep(-.72, .92, longitudinal) * lerp(.72, 1, cells);
                half3 bark = lerp(_BaseColor.rgb, _TipColor.rgb, grain * (.45 + .55 * uv.x));
                half3 normalWS = normalize(input.normalWS);
                Light key = GetMainLight();
                half lit = smoothstep(.14, .27, dot(normalWS, key.direction));
                half3 light = max(SampleSH(normalWS), half3(.24, .26, .22)) + key.color * lit * .69;
                float pulse = pow(.5 + .5 * sin(uv.x * 16 - _Phase * 5.3 + sin(uv.y * 9) * .8), 4);
                float sap = smoothstep(.81, 1.14, longitudinal) * pulse;
                float rim = .68 * (1 - smoothstep(0, .12, lip));
                half3 surface = bark;
                half3 eye = 0;
                if (_Coat > .5)
                {
                    half3 coat = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb;
                    coat *= lerp(half3(.91, .88, .84), half3(.49, .81, .29), input.coatMask.r);
                    surface = lerp(coat, bark, input.coatMask.b);
                    eye = half3(1.04, .94, .37) * input.coatMask.g * (.55 + _Energy * .70);
                    sap *= lerp(.42, 1, input.coatMask.b);
                }
                return half4(surface * light + _Tint.rgb * _Energy * (sap * .62 + rim) + eye, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            ZWrite On

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection, _LightPosition;
            struct ShadowSample { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            ShadowSample ShadowVert(float3 positionOS : POSITION, float3 normalOS : NORMAL, float2 uv : TEXCOORD0)
            {
                float3 world = TransformObjectToWorld(positionOS);
                float3 normal = TransformObjectToWorldNormal(normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 direction = normalize(_LightPosition - world);
                #else
                    float3 direction = _LightDirection;
                #endif
                ShadowSample output;
                output.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(world, normal, direction)));
                output.uv = uv;
                return output;
            }

            half4 ShadowFrag(ShadowSample input) : SV_Target
            {
                ClipBark(input.uv, BarkCells(input.uv));
                return 0;
            }
            ENDHLSL
        }
    }
}
