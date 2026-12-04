Shader "Contract Slayers/Ruin/Energy"
{
    Properties
    {
        [NoScaleOffset] _RuinFlow ("Linear Flow, Veins, Specks", 2D) = "gray" {}
        [HDR] _Tint ("Condensed Color", Color) = (.15,.007,.046,1)
        [HDR] _Edge ("Hot Edge", Color) = (1.8,.18,.33,1)
        _Control ("Opacity, Motion, Shape, Seed", Vector) = (1,1,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+5" "RenderType"="Transparent" }
        Pass
        {
            Name "Condensed Ruin"
            Cull Off
            ZWrite Off
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_RuinFlow);
            SAMPLER(sampler_RuinFlow);
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint, _Edge;
                float4 _Control;
            CBUFFER_END

            struct Attributes { float3 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half fog : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS);
                output.positionCS = pos.positionCS;
                output.positionWS = pos.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                output.fog = ComputeFogFactor(pos.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float phase = _Control.w + _Time.y * _Control.y;
                float2 uv = input.uv;
                float2 bend = float2(uv.x * 2.3 - phase * .16, uv.y * 1.4 + phase * .083);
                half3 mask = SAMPLE_TEXTURE2D(_RuinFlow, sampler_RuinFlow, bend).rgb;
                half rim = pow(1 - saturate(abs(dot(normalize(input.normalWS),
                    GetWorldSpaceNormalizeViewDir(input.positionWS)))), 2.2);
                half braid = smoothstep(.66, .86, mask.r + (.5 - mask.g) * .39);
                half crack = smoothstep(.30, .078, mask.g);
                half profile = smoothstep(0, .22, 1 - abs(uv.y * 2 - 1));
                half glow = saturate(.19 + rim * .41 + braid * .72 + crack * .46);
                if (_Control.z > .5 && _Control.z < 1.5)
                {
                    float2 p = uv * 2 - 1;
                    half radius = length(p);
                    half front = .75 + .13 * sin(phase * 4.3);
                    profile = 1 - smoothstep(.74, 1, radius);
                    glow = saturate(braid * .72 + (1 - smoothstep(.035,.15,abs(radius - front))) * .72);
                }
                else if (_Control.z > 1.5)
                {
                    profile = saturate(.34 + rim * .43 + crack * .56);
                    glow *= .66 + .34 * sin(17 * uv.x - phase * 8 + mask.r * 8);
                }
                half alpha = saturate(_Control.x * profile * (.53 + glow * .47));
                float crest = smoothstep(.18,.34,glow) * .42 + smoothstep(.57,.72,glow) * .58;
                half3 color = MixFog(lerp(_Tint.rgb, _Edge.rgb, crest), input.fog);
                return half4(color * alpha + _Edge.rgb * glow * (alpha * .28), alpha);
            }
            ENDHLSL
        }
    }
}
