Shader "ContractSlayers/Ash Fire"
{
    Properties
    {
        [HDR] _Tint ("Tint", Color) = (1, 1, 1, 1)
        [NoScaleOffset] _FlowNoise ("Flow noise", 2D) = "gray" {}
        _Shape ("Footprint", Float) = 0
        _Style ("Ground style", Float) = 0
        _Intensity ("Intensity", Float) = 1
        _Progress ("Progress", Float) = 0
        _ArcDot ("Arc limit", Float) = -1
        _Particle ("Particle style", Float) = 0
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

            TEXTURE2D(_FlowNoise);
            SAMPLER(sampler_FlowNoise);
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                float _Shape, _Style, _Intensity, _Progress, _ArcDot, _Particle;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 world : TEXCOORD1;
                half4 color : COLOR;
            };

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

            half4 Particle(float2 uv, half4 tint)
            {
                float2 p = uv * 2 - 1;
                half3 flow = SAMPLE_TEXTURE2D(_FlowNoise, sampler_FlowNoise, uv * 1.63 - float2(0, _Time.y * .68)).rgb;
                float ellipse = saturate(1 - dot(p, p));
                half3 color = tint.rgb;
                float opacity;

                if (_Particle < 1.5)
                {
                    float kernel = saturate(1 - abs(p.x) * 1.8 - abs(p.y) * .95);
                    opacity = ellipse * (.26 + .74 * kernel);
                    color *= (1.2 + kernel * 2.2);
                }
                else if (_Particle < 2.5)
                {
                    float tear = saturate(1 - length(float2(p.x * lerp(1.17, 1.82, uv.y), p.y + .12)));
                    opacity = smoothstep(.035, .52, tear * (.7 + flow.r) - .085 * flow.g) * ellipse;
                    color = lerp(color * .62, max(color * 1.7, half3(.8, .25, .055)), smoothstep(.1, .68, tear));
                }
                else if (_Particle < 3.5)
                {
                    float cloud = smoothstep(.04, .54, ellipse * (flow.r + .22));
                    opacity = cloud * (flow.g * .45 + .55) * .67;
                    color *= .54 + .67 * flow.g;
                }
                else if (_Particle < 4.5)
                {
                    // Trail UV x follows the swing, while y crosses the ribbon.
                    float band = saturate(1 - abs(p.y + (flow.r - .5) * .22));
                    float hot = pow(band, 3) * (.54 + .46 * flow.b);
                    opacity = smoothstep(.12, .62, band) * (.43 + .57 * flow.r) * smoothstep(0, .12, uv.x);
                    color = color * (.70 + 1.6 * hot) + hot * max(color - .22, 0);
                }
                else
                {
                    // Mesh particles use their silhouette; one side retains a thin strip of heat.
                    opacity = 1;
                    color = lerp(color * .35, color * 2.3, smoothstep(.47, .94, uv.y) * (.55 + .45 * flow.r));
                }
                return half4(color, opacity * tint.a);
            }

            half4 Ground(Varyings input)
            {
                float2 uv = input.uv * 2 - 1;
                bool radial = _Shape > .5 && _Shape < 2.5;
                float r = length(uv);
                float distance = radial ? r : max(abs(uv.x), abs(uv.y));
                float aa = clamp(fwidth(distance), .002, .031);
                float inside = 1 - smoothstep(1 - aa, 1, distance);
                float rim = smoothstep(.895 - aa, .973, distance);
                float angle = atan2(uv.x, uv.y);
                if (_Shape > 1.5 && _Shape < 2.5)
                {
                    float facing = uv.y / max(r, .001);
                    inside *= smoothstep(_ArcDot, _ArcDot + .025, facing);
                    rim = max(rim, (1 - smoothstep(_ArcDot + .012, _ArcDot + .065, facing)) * smoothstep(.07, .2, r));
                }
                if (_Style > 2.5 && _Style < 3.5)
                {
                    float arc = abs(r - _Progress);
                    float shock = (1 - smoothstep(.014, .055 + .032 * _Progress, arc)) * smoothstep(.02, .16, _Progress);
                    float wake = (1 - smoothstep(.045, .22, arc)) * (1 - step(_Progress, r));
                    return half4(_Tint.rgb * (1 + shock * .9), inside * _Intensity * _Tint.a * (.55 * shock + .18 * wake));
                }

                half3 flow = SAMPLE_TEXTURE2D(_FlowNoise, sampler_FlowNoise, input.world * .30 + float2(_Time.y * .027, 0)).rgb;
                float fissure = abs(frac(input.world.x * 1.38 + input.world.y * .82 + flow.r * 1.9) - .5);
                float coal = (1 - smoothstep(.026, .121, fissure)) * smoothstep(.26, .63, flow.g);
                float ember = coal * (.72 + .28 * sin(_Time.y * 4 + flow.r * 11));
                if (_Style > 1.5)
                {
                    float sliver = (1 - smoothstep(.018, .063, abs(r - .73))) * flow.b;
                    float aura = _Style > 3.5 ? .14 * sliver * (.62 + .38 * _Progress) : 0;
                    return half4(_Tint.rgb * (.28 + ember * 1.3), inside * _Intensity * _Tint.a * (ember * .36 + aura));
                }

                float stripe = 0;
                if (_Shape > 2.5)
                {
                    stripe = (1 - smoothstep(.035, .102, abs(frac(input.uv.y * 6 - _Progress * .56 + abs(uv.x) * 1.15) - .5)))
                        * (1 - smoothstep(.44, .68, abs(uv.x)));
                }
                float ticks = radial ? smoothstep(.74, .96, cos(angle * 12)) : smoothstep(.72, .99, cos(input.uv.y * 56));
                float pulse = (1 - smoothstep(.024, .105, abs(distance - _Progress))) * .18;
                bool warning = _Style < .5;
                float etched = (1 - smoothstep(.028, .074, abs(distance - .882))) * ticks;
                float edge = rim * (.57 + .23 * ticks) + .34 * etched;
                float fill = warning ? .095 + pulse + .29 * stripe : .06 + (ember * .53 + .13 * stripe) * _Intensity;
                float age = warning ? 1 : lerp(.52, 1, _Intensity);
                half3 hot = _Tint.rgb * (1 + .70 * edge + (warning ? .2 * stripe : ember * .7));
                return half4(hot, inside * saturate(edge * age + fill) * _Tint.a);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                if (_Particle > .5) return Particle(input.uv, input.color * _Tint);
                return Ground(input);
            }
            ENDHLSL
        }
    }
}
