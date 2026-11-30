Shader "ContractSlayers/Monolith Particles"
{
    Properties
    {
        [Enum(Dust,0,Sparks,1,Chips,2,Ribbon,3,Boundary,4)] _Mode ("Style", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 0
        [HDR] _BaseColor ("Tint", Color) = (1,1,1,1)
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }

        Pass
        {
            Name "Mineral particles"
            Blend One OneMinusSrcAlpha
            Cull [_Cull]
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float _Mode;
            CBUFFER_END

            struct Attributes { float3 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; half light : TEXCOORD1; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.uv = input.uv;
                output.color = input.color * _BaseColor;
                output.light = .57 + .43 * dot(TransformObjectToWorldNormal(input.normalOS), half3(-.28,.85,.43));
                return output;
            }

            float DustNoise(float2 p)
            {
                float2 f = frac(p), c = floor(p);
                f = f * f * (3.0 - 2.0 * f);
                float s = dot(c,float2(1.0,57.0));
                float4 hash = frac(sin(s + float4(0.0,1.0,57.0,58.0)) * 4317.31);
                return lerp(lerp(hash.x, hash.y, f.x), lerp(hash.z, hash.w, f.x), f.y);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv * 2.0 - 1.0;
                half3 tint = input.color.rgb;
                half opacity = input.color.a;
                if (_Mode < .5)
                {
                    float noise = .67 * DustNoise(input.uv * 5.2) + .33 * DustNoise(input.uv * 12.1);
                    float mask = saturate(1.0 - dot(uv,uv) + (noise - .62) * .59);
                    opacity *= mask * mask * (.38 + .61 * noise);
                    tint *= lerp(.56,1.15,noise) * (.85 + input.uv.y * .28);
                }
                else if (_Mode < 1.5)
                {
                    float edge = 1.0 - smoothstep(.23,1.0,dot(uv * float2(1.52,.84), uv * float2(1.52,.84)));
                    opacity *= edge;
                    tint *= 1.10 + 1.3 * edge * edge;
                }
                else if (_Mode < 2.5)
                {
                    tint *= saturate(input.light) * (.88 + input.uv.y * .13);
                }
                else if (_Mode < 3.5)
                {
                    float across = abs(uv.y);
                    float sutures = .64 + .36 * sin(input.uv.x * 49.0 - _Time.y * 16.0 + uv.y * 5.2);
                    opacity *= (1.0 - smoothstep(.16,1.0,across)) * (.59 + sutures * .41);
                    tint *= .77 + (1.0 - across) * .98;
                }
                else
                {
                    opacity *= 1.0 - smoothstep(.47,1.0,abs(uv.y));
                    tint *= 1.15;
                }
                clip(opacity - .006);
                return half4(tint * opacity, opacity);
            }
            ENDHLSL
        }
    }
}
