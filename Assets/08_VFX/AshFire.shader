Shader "ContractSlayers/Ash Fire"
{
    Properties
    {
        [HDR] _Tint ("Tint", Color) = (1, 1, 1, 1)
        _Shape ("Disc", Float) = 0
        _Intensity ("Fire intensity", Float) = 0
        _Progress ("Warning progress", Float) = 0
        _Particle ("Particle", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                float _Shape, _Intensity, _Progress, _Particle;
            CBUFFER_END

            struct Attributes { float3 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float2 world : TEXCOORD1; half4 color : COLOR; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 world = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(world);
                output.uv = input.uv;
                output.world = world.xz;
                output.color = input.color;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv * 2 - 1;
                if (_Particle > .5)
                {
                    float falloff = saturate(1 - dot(uv, uv));
                    half3 fire = lerp(input.color.rgb, max(input.color.rgb, float3(1.2, .48, .11)), falloff * saturate(input.color.r - .4));
                    return half4(fire * _Tint.rgb, falloff * falloff * input.color.a * _Tint.a);
                }

                float distance = lerp(max(abs(uv.x), abs(uv.y)), length(uv), _Shape);
                float inside = 1 - smoothstep(.98, 1, distance);
                float rim = smoothstep(.86, .93, distance) * inside;
                float2 p = input.world * 3.7;
                float warped = p.x + p.y * .38 + sin(p.y * 1.9 + sin(p.x * .9)) * .65;
                float crack = 1 - smoothstep(.027, .105, abs(frac(warped) - .5));
                crack *= smoothstep(-.25, .55, sin(p.y * .87 - p.x * 1.14));
                float flicker = .77 + .23 * sin(_Time.y * 7.4 + p.y * 1.9 - p.x * .6);
                float pulse = saturate(1 - abs(distance - _Progress) * 23) * .15;
                half3 color = _Tint.rgb * (1 + 1.1 * rim + crack * _Intensity * flicker);
                float alpha = inside * (.07 + pulse + _Intensity * (.12 + .38 * crack * flicker)) + rim * .78;
                return half4(color, saturate(alpha) * _Tint.a);
            }
            ENDHLSL
        }
    }
}
