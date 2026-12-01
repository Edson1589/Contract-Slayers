Shader "Contract Slayers/Ruin/Mineral"
{
    Properties
    {
        [NoScaleOffset] _RuinFlow ("Linear Flow, Veins, Specks", 2D) = "gray" {}
        _Tint ("Mineral Face", Color) = (.16,.035,.075,1)
        [HDR] _Edge ("Energy Below The Surface", Color) = (1.4,.12,.35,1)
        _Mineral ("Reveal, Wear, Pulse, Pillar", Vector) = (1,0,.25,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest" "RenderType"="TransparentCutout" }
        Pass
        {
            Name "Faceted Ruin"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Back
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_RuinFlow);
            SAMPLER(sampler_RuinFlow);
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint, _Edge;
                float4 _Mineral;
            CBUFFER_END

            struct Attributes { float3 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float3 local : TEXCOORD2;
                half fog : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS);
                output.positionCS = pos.positionCS;
                output.positionWS = pos.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.local = input.positionOS;
                output.fog = ComputeFogFactor(pos.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 p = input.local;
                half3 mask = SAMPLE_TEXTURE2D(_RuinFlow, sampler_RuinFlow, p.xy * .79 + p.z * float2(.37,.27)).rgb;
                half height = saturate(p.y * .34);
                half dissolve = _Mineral.x * 1.28 - saturate(height * .55 + mask.b * .47 + .05);
                clip(dissolve);
                half lip = 1 - smoothstep(0, .12, dissolve);
                half3 n = normalize(input.normalWS);
                half bright = saturate(dot(n, GetMainLight().direction));
                half rim = pow(1 - saturate(dot(n, GetWorldSpaceNormalizeViewDir(input.positionWS))), 3);
                half crack = smoothstep(.09 + .2 * _Mineral.y, .04, mask.g);
                half flow = .75 + .25 * sin(p.y * (4 + 6 * _Mineral.w) - _Time.y * 3.7 + mask.r * 4);
                half filing = .21 + .12 * rim + bright * .67;
                half3 color = _Tint.rgb * filing * (.64 + mask.r * .62);
                color += _Edge.rgb * (lip * .95 + crack * flow * (_Mineral.z + _Mineral.y * .59) + rim * .09);
                return half4(MixFog(color, input.fog), 1);
            }
            ENDHLSL
        }
    }
}
