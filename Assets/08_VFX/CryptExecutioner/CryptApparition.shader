Shader "Contract Slayers/Crypt/Apparition"
{
    Properties
    {
        [HDR] _Tint ("Spectral Body", Color) = (.08,.045,.24,1)
        [HDR] _Core ("Spectral Edge", Color) = (.64,.59,1.55,1)
        [NoScaleOffset] _CryptPatterns ("Shadow and Flow", 2D) = "gray" {}
        _Fade ("Opacity", Range(0,1)) = .7
        _Reveal ("Reveal", Range(0,1)) = 1
        _CryptHeight ("Ground Y and Inverse Height", Vector) = (0,.45,0,0)
        _Refract ("Scene Refraction", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Back
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            TEXTURE2D(_CryptPatterns);
            SAMPLER(sampler_CryptPatterns);
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint, _Core;
                half _Fade, _Reveal, _Refract;
                float4 _CryptHeight;
            CBUFFER_END

            struct Attributes { float3 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half fog : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS);
                output.positionCS = position.positionCS;
                output.positionWS = position.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.fog = ComputeFogFactor(position.positionCS.z);
                return output;
            }

            float CellNoise(float3 cell)
            {
                cell = frac(cell * float3(.1031, .11369, .13787));
                cell += dot(cell, cell.yxz + 19.19);
                return frac((cell.x + cell.y) * cell.z);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 p = input.positionWS;
                float height = saturate((p.y - _CryptHeight.x) * _CryptHeight.y);
                float noise = CellNoise(floor(p * 17 + _Time.y * .32));
                float threshold = height * .62 + noise * .36;
                float cut = _Reveal * 1.08 - threshold - .06;
                clip(cut);
                half3 normal = normalize(input.normalWS);
                half rim = pow(1 - saturate(dot(normal, GetWorldSpaceNormalizeViewDir(p))), 2.2);
                half dissolve = 1 - smoothstep(.005, .11, cut);
                half flow = SAMPLE_TEXTURE2D(_CryptPatterns, sampler_CryptPatterns,
                    p.xy * .83 + float2(p.z * .37 + _Time.y * .105, -_Time.y * .37)).g;
                half3 color = lerp(_Tint.rgb * (.66 + flow * .56), _Core.rgb,
                    saturate(rim * .68 + dissolve * .74 + flow * .24));
                if (_Refract > .01)
                {
                    float2 offset = (normal.xz + float2(flow - .5, noise - .5)) * (.003 * _Refract);
                    half3 scene = SampleSceneColor(GetNormalizedScreenSpaceUV(input.positionCS) + offset);
                    color = lerp(color, scene * .62 + color * .38, rim * .34 * _Refract);
                }
                half veil = smoothstep(.18,.34, flow) * .52 + smoothstep(.54,.71, flow) * .48;
                return half4(MixFog(color * (.77 + veil * .34), input.fog), _Fade * (.62 + rim * .27 + dissolve * .11));
            }
            ENDHLSL
        }
    }
}
