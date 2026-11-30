Shader "ContractSlayers/Heath Bark"
{
    Properties
    {
        _BaseColor ("Bark", Color) = (.22, .16, .07, 1)
        _TipColor ("Moss", Color) = (.38, .55, .15, 1)
        [HDR] _Tint ("Sap light", Color) = (.23, .86, .28, 1)
        _Reveal ("Growth", Range(0, 1.2)) = 1.2
        _Fade ("Dissolve", Range(0, 1)) = 1
        _Phase ("Sap phase", Float) = 0
        _Energy ("Sap intensity", Range(0, 2)) = .35
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest" "RenderType"="TransparentCutout" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor, _TipColor, _Tint;
                float _Reveal, _Fade, _Phase, _Energy;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 normalWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float cells = frac(sin(dot(floor(uv * float2(57, 29)), float2(36.9, 71.3))) * 43758.55);
                float lip = _Reveal - uv.x - (cells - .5) * .095;
                clip(min(lip, _Fade - max(.0001, cells)));
                float longitudinal = sin(uv.y * 19 + 1.4 * sin(uv.x * 12 + uv.y * 5));
                longitudinal += .29 * sin(uv.y * 53 - uv.x * 7 + cells * .71);
                float grain = smoothstep(-.72, .92, longitudinal) * lerp(.72, 1, cells);
                half3 bark = lerp(_BaseColor.rgb, _TipColor.rgb, grain * (.45 + .55 * uv.x));
                half3 normalWS = normalize(input.normalWS);
                Light key = GetMainLight();
                half3 light = max(SampleSH(normalWS), half3(.28, .26, .22)) + key.color * saturate(dot(normalWS, key.direction)) * .72;
                float pulse = pow(.5 + .5 * sin(uv.x * 16 - _Phase * 5.3 + sin(uv.y * 9) * .8), 4);
                float sap = smoothstep(.81, 1.14, longitudinal) * pulse;
                float rim = .68 * (1 - smoothstep(0, .12, lip));
                return half4(bark * light + _Tint.rgb * _Energy * (sap * .62 + rim), 1);
            }
            ENDHLSL
        }
    }
}
