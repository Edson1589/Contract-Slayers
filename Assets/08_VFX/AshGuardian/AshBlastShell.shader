Shader "ContractSlayers/Ash Blast Shell"
{
    Properties
    {
        [HDR] _Tint ("Heat", Color) = (1.3, .44, .09, 1)
        [NoScaleOffset] _FlowNoise ("Ash and ember grain", 2D) = "gray" {}
        [HideInInspector] _Intensity ("Intensity", Float) = 1
        [HideInInspector] _Progress ("Expansion", Float) = 0
        [HideInInspector] _Motion ("Decorative motion", Float) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+6" "RenderType"="Transparent" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend One One
            ColorMask RGB

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_FlowNoise);
            SAMPLER(sampler_FlowNoise);
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                float _Intensity, _Progress, _Motion;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float3 directionOS : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.directionOS = input.positionOS;
                return output;
            }

            half4 Frag(Varyings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                float3 radial = normalize(input.directionOS);
                float2 uv = float2(radial.x + radial.z * .56, radial.y - radial.z * .31);
                float drift = _Progress * _Motion;
                half3 flow = SAMPLE_TEXTURE2D(_FlowNoise, sampler_FlowNoise,
                    uv * float2(.95, 1.55) + float2(.17, -.48) * drift).rgb;
                half3 grain = SAMPLE_TEXTURE2D(_FlowNoise, sampler_FlowNoise,
                    uv * float2(2.2, 3.7) + float2(-.21, -.92) * drift + .31).rgb;
                half viewDot = abs(dot(normalize(input.normalWS), GetWorldSpaceNormalizeViewDir(input.positionWS)));
                half rim = pow(1 - saturate(viewDot), 3);
                half flame = smoothstep(.41, .75, flow.r * .68 + grain.r * .32);
                half embers = smoothstep(.62, .84, grain.b) * smoothstep(.45, .77, flow.g);
                half strength = .055 + rim * (.52 + .32 * flame) + .24 * flame + .18 * embers;
                half heat = saturate(.82 * rim + .46 * flame + .33 * embers);
                float facets = smoothstep(.20, .36, heat) * .43 + smoothstep(.58, .73, heat) * .57;
                half3 color = lerp(_Tint.rgb * .31, _Tint.rgb + half3(.48, .27, .11), facets);
                // Keep the back surface visible from inside without washing out the floor.
                half faceWeight = IS_FRONT_VFACE(face, 1.0h, .22h);
                return half4(color * (strength * _Intensity * faceWeight), 0);
            }
            ENDHLSL
        }
    }
}
