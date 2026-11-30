Shader "ContractSlayers/Ash Ground Telegraph"
{
    Properties
    {
        [HDR] _Tint ("Heat or steel", Color) = (1.3, .44, .09, 1)
        [NoScaleOffset] _FlowNoise ("Ash and ember grain", 2D) = "gray" {}
        _IronColor ("Blackened iron", Color) = (.068, .054, .047, 1)
        _AshColor ("Ash bed", Color) = (.19, .125, .098, 1)
        [HideInInspector] _Shape ("Box, disc, sector, lane", Float) = 0
        [HideInInspector] _Style ("Warning or active", Float) = 0
        [HideInInspector] _Intensity ("Heat strength", Range(0, 1)) = 1
        [HideInInspector] _Progress ("Anticipation", Range(0, 1)) = 0
        [HideInInspector] _ArcDot ("Sector limit", Float) = -1
        [HideInInspector] _HalfSize ("Half size", Vector) = (1, 1, 0, 0)
        [HideInInspector] _Mark ("Ground emblem", Float) = 0
        [HideInInspector] _Motion ("Decorative motion", Float) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-15" "RenderType"="Transparent" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_FlowNoise);
            SAMPLER(sampler_FlowNoise);
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint, _IronColor, _AshColor;
                float4 _HalfSize;
                float _Shape, _Style, _Intensity, _Progress, _ArcDot, _Mark, _Motion;
            CBUFFER_END

            struct Attributes { float3 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float2 world : TEXCOORD1; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 position = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(position);
                output.uv = input.uv;
                output.world = position.xz;
                return output;
            }

            float Stroke(float coordinate, float center, float width, float aa)
            {
                return 1 - smoothstep(max(0, width - aa), width + aa, abs(coordinate - center));
            }

            float Flame(float2 p)
            {
                float rise = saturate((p.y + .55) / 1.3);
                float bend = rise * rise * .26 - rise * .14;
                float carved = abs(p.x - bend) - sin(3.14159 * rise) * (.32 - rise * .19);
                float edge = max(carved, max(-.54 - p.y, p.y - .73));
                float wick = 1 - smoothstep(.07, .18, abs(p.x + .05) + abs(p.y + .21) * .57);
                return (1 - smoothstep(-.022, .039, edge)) * (1 - wick);
            }

            float Emblem(float2 p)
            {
                if (_Mark < .5)
                {
                    float cut = abs(p.y + p.x * .44 - .31 * p.x * p.x);
                    float taper = saturate(1 - abs(p.x));
                    return max(Stroke(cut, 0, .134 * taper, .034), Stroke(cut, .29, .036, .029) * taper);
                }
                if (_Mark < 2.5)
                {
                    float tip = Stroke(p.y + abs(p.x) * 1.4, .54, .107, .035) * (1 - smoothstep(.36, .54, abs(p.x)));
                    float hilt = Stroke(p.y, -.39, .082, .028) * (1 - smoothstep(.20, .32, abs(p.x)));
                    float blade = Stroke(p.x, 0, .059, .029) * smoothstep(-.72, -.52, p.y) * (1 - smoothstep(.21, .38, p.y));
                    float seal = Stroke(abs(p.x) + abs(p.y) * .66, .43, .045, .026) * step(1.5, _Mark);
                    return max(seal, max(tip, max(blade, hilt)));
                }
                if (_Mark < 3.5)
                {
                    float diamond = Stroke(abs(p.x) * 1.08 + abs(p.y), .47, .067, .028);
                    float strike = Stroke(p.x, 0, .13, .032) * (1 - smoothstep(.49, .78, abs(p.y)));
                    return max(diamond, strike);
                }
                if (_Mark < 4.5)
                {
                    return max(Flame(p * float2(1.42, 1)),
                        max(Flame((p + float2(.35, .25)) * 1.63), Flame((p - float2(.32, -.17)) * 1.78)));
                }
                if (_Mark < 5.5)
                {
                    float r = length(p);
                    float blade = smoothstep(.88, .98, abs(cos(atan2(p.x, p.y + .00001) * 4)));
                    float sparks = blade * smoothstep(.34, .46, r) * (1 - smoothstep(.59, .80, r));
                    return max(sparks, Stroke(abs(p.x) + abs(p.y), .41, .078, .030));
                }
                return Stroke(abs(p.x) + abs(p.y) * .77, .47, .068, .032);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 halfSize = max(_HalfSize.xy, .0001);
                float2 p = (input.uv * 2 - 1) * halfSize;
                bool lane = _Shape > 2.5;
                bool radial = _Shape > .5 && !lane;
                float r = length(p);
                float2 boxMargin = halfSize - abs(p);
                float circleMargin = halfSize.x - r;
                float distance = radial ? circleMargin : min(boxMargin.x, boxMargin.y);
                float edgeTrack = radial ? atan2(p.x, p.y + .00001) * 2.54648 : lerp(p.x, p.y, step(boxMargin.x, boxMargin.y)) * 1.52;
                if (radial && _Shape > 1.5 && _ArcDot > -.9999)
                {
                    float toSide = p.y * sqrt(saturate(1 - _ArcDot * _ArcDot)) - abs(p.x) * _ArcDot;
                    distance = min(distance, toSide);
                    edgeTrack = lerp(edgeTrack, r * 1.52, step(toSide, circleMargin));
                }

                float aa = clamp(fwidth(distance) * .64, .004, .054);
                clip(distance);
                float inside = smoothstep(0, aa, distance);
                float active = step(.5, _Style);
                float progress = saturate(_Progress);
                float clock = _Time.y * _Motion;
                half3 noise = SAMPLE_TEXTURE2D(_FlowNoise, sampler_FlowNoise, input.world * .39).rgb;
                float crack = abs(frac(dot(input.world, float2(1.36, -.88)) + noise.r * 1.62) - .5);
                float seam = (1 - smoothstep(.027, .089, crack)) * smoothstep(.32, .71, noise.g);
                float ember = seam * (.66 + .34 * cos(noise.b * 10 - clock * 3.4));

                float joint = abs(frac(edgeTrack + .28) - .5);
                float rim = Stroke(distance, .045, .037, aa);
                float plate = (1 - smoothstep(.195, .275, distance)) * smoothstep(.060, .110, distance);
                float chamfer = (.43 - joint) * .32 + .122;
                float bronze = Stroke(distance, chamfer, .032, aa) * (1 - smoothstep(.385, .45, joint));
                float rivet = Stroke(distance, .144, .026, aa) * (1 - smoothstep(.072, .138, joint));
                float etching = Stroke(distance, .259, .015, aa) * (1 - smoothstep(.21, .40, joint));

                float front = radial ? r : (lane ? p.y + halfSize.y : length(p / halfSize) * min(halfSize.x, halfSize.y));
                float reach = lane ? halfSize.y * 2 : (radial ? halfSize.x : min(halfSize.x, halfSize.y));
                float wave = Stroke(front, reach * progress, .037 + progress * .016, aa) *
                    smoothstep(.05, .17, progress) * (1 - smoothstep(.91, 1, progress)) * (1 - active);
                float sigil = 0;
                float arrows = 0;
                if (lane)
                {
                    float lateral = abs(p.x) / halfSize.x;
                    float travel = (front + abs(p.x) * .86) * .82 - clock * .13;
                    arrows = Stroke(frac(travel), .51, .060, .022) * (1 - smoothstep(.52, .77, lateral));
                }
                else
                {
                    float2 mark = p;
                    if (radial && _Shape > 1.5) mark.y -= halfSize.x * .59;
                    float scale = min(halfSize.x, halfSize.y) * (_Shape > 1.5 ? .32 : .42);
                    mark /= max(.23, scale);
                    if (dot(mark, mark) < 1.33) sigil = Emblem(mark);
                }

                half3 metal = lerp(_Tint.rgb * .59, _Tint.rgb, .30 * noise.b + .3);
                half3 polished = lerp(half3(1.26, 1.09, .78), half3(.76, 1.14, 1.27), step(_Tint.r, _Tint.b));
                half3 edgeLight = lerp(_Tint.rgb, polished, lerp(.55, .17, active));
                half3 color = lerp(_IronColor.rgb, _AshColor.rgb, noise.r);
                color = lerp(color, metal, saturate(sigil * .82 + wave * .64 + ember * lerp(.21, .61, active)));
                color = lerp(color, _IronColor.rgb, plate * .82);
                color = lerp(color, metal, saturate(bronze * .63 + etching * .44));
                color = lerp(color, edgeLight, saturate(rim + rivet * .60 + arrows * .61));
                float intensity = lerp(1, lerp(.74, 1, _Intensity), active);
                float fill = .19 + .086 * progress + active * .068;
                float alpha = fill + plate * .53 + rim * .36 + etching * .091 +
                    wave * .20 + sigil * .34 + arrows * .33 + ember * active * .14;
                return half4(color, inside * saturate(alpha) * intensity * _Tint.a);
            }
            ENDHLSL
        }
    }
}
