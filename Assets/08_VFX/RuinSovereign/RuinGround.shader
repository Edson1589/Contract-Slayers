Shader "Contract Slayers/Ruin/Ground"
{
    Properties
    {
        [NoScaleOffset] _RuinFlow ("Linear Flow, Veins, Specks", 2D) = "gray" {}
        [HDR] _Tint ("Danger Color", Color) = (1,.48,.14,1)
        [HDR] _Edge ("Boundary Color", Color) = (1,.82,.44,1)
        _Rule ("Cosine, Inner Radius, Corridor, Shape", Vector) = (-1,0,0,0)
        _Control ("Opacity, Charge, Impact, Pattern", Vector) = (.6,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-20" "RenderType"="Transparent" }
        Pass
        {
            Name "Committed Ground"
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_RuinFlow);
            SAMPLER(sampler_RuinFlow);
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint, _Edge;
                float4 _Rule, _Control;
            CBUFFER_END

            struct Attributes { float3 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 local : TEXCOORD0; half fog : TEXCOORD1; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.local = input.positionOS.xz;
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.local;
                float r = length(p);
                float d = 1 - r;
                if (_Rule.x > -.999) d = min(d, p.y - r * _Rule.x);
                if (_Rule.y > 0) d = min(d, r - _Rule.y);
                if (_Rule.w > .5 && _Rule.w < 1.5) d = 1 - max(abs(p.x), abs(p.y));
                if (_Rule.w > 1.5) d = min(d, abs(p.y) - _Rule.z);
                clip(d + .0001);

                half edge = 1 - smoothstep(.008, .035, d);
                half graduation = 1 - smoothstep(.01, .035, abs(d - .095));
                float pattern = _Control.w;
                float flow = _Time.y * (pattern > 1.5 && pattern < 2.5 ? 1.15 : -.58);
                half3 mask = SAMPLE_TEXTURE2D(_RuinFlow, sampler_RuinFlow, p * 1.66 + float2(flow * .065, -.038 * flow)).rgb;
                half veins = smoothstep(.18, .055, mask.g) * smoothstep(.06,.6, d);
                half advance = smoothstep(.11, 0, abs(r - saturate(_Control.y)));
                if (_Rule.w > .5 && _Rule.w < 1.5)
                    advance = smoothstep(.06, .015, abs(frac((p.y - abs(p.x) * .33) * 4 + flow) - .5));
                half marks = graduation * smoothstep(.06, .48, frac((atan2(p.x,p.y + 1e-4) + PI) * 3.82));
                half sigil = veins * (.5 + .5 * _Control.y) + advance * (.10 + .13 * _Control.z);
                half alpha = (_Control.z * .16 + .055 + edge * .53 + marks * .18 + sigil * (.21 + saturate(pattern) * .14));
                half3 color = lerp(_Tint.rgb * (.55 + .38 * mask.r), _Edge.rgb, saturate(edge * .75 + marks * .56 + sigil * .62));
                return half4(MixFog(color, input.fog), saturate(alpha * _Control.x));
            }
            ENDHLSL
        }
    }
}
