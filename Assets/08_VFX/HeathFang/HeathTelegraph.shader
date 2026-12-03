Shader "ContractSlayers/Heath Telegraph"
{
    Properties
    {
        [HDR] _RimColor ("Amber edge", Color) = (1.03, .76, .37, 1)
        [HDR] _ImpactColor ("Impact edge", Color) = (1.11, .34, .13, 1)
        _BarkColor ("Dark bark", Color) = (.13, .077, .036, 1)
        _SapColor ("Moss and sap", Color) = (.46, .59, .20, 1)
        _GroundColor ("Interior", Color) = (.11, .15, .065, 1)
        [HideInInspector] _TelegraphSize ("Half-size and sector sine/cosine", Vector) = (1, 1, 1, 0)
        [HideInInspector] _TelegraphShape ("Footprint", Float) = 0
        [HideInInspector] _TelegraphMark ("Mark", Float) = 0
        [HideInInspector] _TelegraphActive ("Active", Float) = 0
        [HideInInspector] _Progress ("Anticipation", Float) = 0
        [HideInInspector] _Phase ("Flow phase", Float) = 0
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

            CBUFFER_START(UnityPerMaterial)
                half4 _RimColor, _ImpactColor, _BarkColor, _SapColor, _GroundColor;
                float4 _TelegraphSize;
                float _TelegraphShape, _TelegraphMark, _TelegraphActive, _Progress, _Phase;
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

            float Band(float value, float center, float width, float aa)
            {
                return 1 - smoothstep(max(0, width - aa), width + aa, abs(value - center));
            }

            float Spine(float2 p, float bend, float width)
            {
                float height = saturate((p.y + .44) / 1.20);
                float side = abs(p.x - bend * height * height) - width * lerp(1, .03, height);
                float cap = max(-.44 - p.y, p.y - .76);
                return 1 - smoothstep(-.016, .032, max(side, cap));
            }

            float RootBranch(float2 p)
            {
                float stem = abs(p.x - .18 * sin(p.y * 5));
                float fork = abs(p.x + p.y * .57 - .10);
                float stemMask = Band(stem, 0, lerp(.12, .022, saturate(p.y + .22)), .026) * smoothstep(-.31, -.09, p.y);
                float forkMask = Band(fork, 0, .059, .025) * smoothstep(.08, .18, p.y) * (1 - smoothstep(.49, .65, p.y));
                return max(stemMask * (1 - smoothstep(.63, .83, p.y)), forkMask);
            }

            float Mark(float2 p)
            {
                if (_TelegraphMark < .5)
                {
                    float center = Spine(p, .14, .20);
                    float left = Spine((p + float2(.35, .02)) * 1.31, -.23, .17);
                    float right = Spine((p - float2(.35, -.04)) * 1.23, .27, .16);
                    return max(center, max(left, right));
                }
                if (_TelegraphMark < 1.5)
                {
                    float2 left = float2(-.5 * p.x + .866 * p.y, -.866 * p.x - .5 * p.y);
                    float2 right = float2(-.5 * p.x - .866 * p.y, .866 * p.x - .5 * p.y);
                    return max(RootBranch(p), max(RootBranch(left), RootBranch(right)));
                }
                if (_TelegraphMark < 2.5)
                {
                    float2 shaft = float2(p.x * .80 - p.y * .60, p.x * .60 + p.y * .80);
                    float head = Spine((shaft - float2(0, .16)) * float2(.96, 1.16), .062, .20);
                    float tail = Band(shaft.x, 0, .055, .028) * smoothstep(-.79, -.63, shaft.y) * (1 - smoothstep(-.04, .1, shaft.y));
                    float vane = Band(abs(shaft.x) * .80 - shaft.y, .55, .053, .024) * (1 - smoothstep(.22, .34, abs(shaft.x)));
                    float sideSliver = Spine((shaft - float2(.29, -.06)) * float2(1.68, 1.48), .20, .105);
                    return max(max(head, sideSliver * .76), max(tail, vane));
                }
                if (_TelegraphMark > 3.5)
                {
                    float2 pair = float2(abs(p.x) - .37, .10 - p.y);
                    float fangs = Spine(pair * float2(1.30, 1.38), -.115, .195);
                    float jaw = Band(p.y, .44 - .37 * p.x * p.x, .060, .023) *
                        (1 - smoothstep(.53, .69, abs(p.x)));
                    return max(fangs, jaw);
                }
                float2 claw = float2(p.x * .92 - p.y * .39, p.x * .39 + p.y * .92);
                return max(Spine((claw + float2(.31, .07)) * 1.13, -.10, .093),
                    max(Spine(claw, -.16, .11), Spine((claw - float2(.31, .08)) * 1.12, -.11, .092)));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 halfSize = _TelegraphSize.xy;
                float2 p = (input.uv * 2 - 1) * halfSize;
                bool lane = _TelegraphShape > 1.5;
                bool sector = _TelegraphShape > .5 && !lane;
                float radius = length(p);
                float toRim = halfSize.x - radius;
                float detail = atan2(p.x, p.y) * 2.54648;
                if (lane)
                {
                    toRim = min(halfSize.x - abs(p.x), halfSize.y - abs(p.y));
                    detail = p.y * 1.84 + abs(p.x) * .35;
                }
                else if (sector)
                {
                    float toSide = p.y * _TelegraphSize.z - abs(p.x) * _TelegraphSize.w;
                    toRim = min(toRim, toSide);
                    detail = lerp(detail, radius * 1.85, step(toSide, halfSize.x - radius));
                }

                float aa = clamp(fwidth(toRim) * .66, .005, .052);
                clip(toRim);
                float interior = smoothstep(0, aa, toRim);
                bool packling = _TelegraphMark > 3.5;
                if (packling) toRim *= 1.27;
                float2 world = input.world;
                float grain = .5 + .5 * sin(world.x * 9.4 + world.y * 5.2 + 1.8 * sin(world.y * 11.7 - world.x * 3.3));
                float grainLight = .5 + .5 * sin(world.y * 17.4 - world.x * 12.7);
                float braid = sin(detail * 6.28318);
                float bark = (1 - smoothstep(.145, .249, toRim + (grain - .5) * .034));
                float weave = max(Band(toRim, .114 + .032 * braid, .016, aa),
                    Band(toRim, .156 - .034 * braid, .012, aa) * .70);
                weave *= lerp(.48, .92, grain);
                float needle = abs(frac(detail + .22) * 2 - 1);
                float teeth = smoothstep(.151, .195, toRim) *
                    (1 - smoothstep(.0, aa + .017, toRim - .167 - (1 - needle) * .143));

                float outline = Band(toRim, .040, .032, aa);
                float serration = Band(toRim, .265, .013, aa) * smoothstep(.50, .87, abs(braid));
                float front = lane ? p.y + halfSize.y : radius;
                float reach = lane ? halfSize.y * 2 : halfSize.x;
                float progress = saturate(_Progress);
                float wave = Band(front, progress * reach, .036 + .021 * progress, aa) *
                    smoothstep(.02, .14, progress) * (1 - smoothstep(.92, 1, progress)) * (1 - _TelegraphActive);
                float direction = 0;
                float glyph = 0;
                if (lane)
                {
                    float chevron = frac((front + abs(p.x) * .77) * .82 - _Phase * .23);
                    direction = Band(chevron, .47, .046, .021) * (1 - smoothstep(.46, .71, abs(p.x) / halfSize.x));
                }
                else
                {
                    float2 mark = p;
                    if (sector) mark.y -= halfSize.x * (packling ? .60 : .56);
                    mark /= max(.28, halfSize.x * (sector ? (packling ? .23 : .27) : .39));
                    if (dot(mark, mark) < 1.32) glyph = Mark(mark);
                }

                half3 rim = lerp(_RimColor.rgb, _ImpactColor.rgb, _TelegraphActive);
                half3 color = lerp(_GroundColor.rgb, _BarkColor.rgb, lerp(.11, .49, grain));
                color = lerp(color, _SapColor.rgb, saturate(grainLight * .093 + wave * .43 + glyph * .66));
                color = lerp(color, _BarkColor.rgb, bark * .80);
                color = lerp(color, _SapColor.rgb, saturate(weave * .63 + teeth * .44));
                color = lerp(color, rim, saturate(outline * 1.04 + serration * .35 + direction * .67));
                if (packling) color = lerp(color, rim * .87, glyph * .86);
                float fill = .20 + .084 * progress + .065 * _TelegraphActive;
                float alpha = fill + bark * .43 + teeth * .18 + outline * .30 + serration * .10 +
                    wave * .17 + glyph * .26 + direction * .31;
                return half4(color, interior * saturate(alpha));
            }
            ENDHLSL
        }
    }
}
