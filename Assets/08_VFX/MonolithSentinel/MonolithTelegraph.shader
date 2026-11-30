Shader "ContractSlayers/Monolith Telegraph"
{
    Properties
    {
        [HDR] _WarningColor ("Amber edge", Color) = (1.12,.79,.32,1)
        [HDR] _ImpactColor ("Burning copper edge", Color) = (1.18,.40,.15,1)
        _SlateColor ("Carved slate", Color) = (.035,.077,.096,1)
        _BronzeColor ("Mineral bronze", Color) = (.63,.35,.14,1)
        _VeinColor ("Verdigris inlay", Color) = (.20,.63,.55,1)
        [HideInInspector] _Footprint ("Half size and sector sine and cosine", Vector) = (1,1,0,-1)
        [HideInInspector] _Telegraph ("Charge, active, inner radius, box", Vector) = (0,0,0,0)
        [HideInInspector] _Glyph ("Combat mark", Float) = 0
        [HideInInspector] _Motion ("Decorative animation", Float) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+25" "RenderType"="Transparent" }
        Pass
        {
            Name "Carved warning"
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _WarningColor, _ImpactColor, _SlateColor, _BronzeColor, _VeinColor;
                float4 _Footprint, _Telegraph;
                float _Glyph, _Motion;
            CBUFFER_END

            struct Attributes { float3 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 ground : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.ground = input.positionOS.xz * (2.0 * _Footprint.xy);
                return output;
            }

            float Stroke(float p, float center, float width, float aa)
            {
                return 1.0 - smoothstep(max(0.0, width - aa), width + aa, abs(p - center));
            }

            float Glyph(float2 p)
            {
                float2 a = abs(p);
                float diamond = a.x + a.y * .84;
                float brackets = Stroke(diamond, .92, .037, .023) * (1.0 - smoothstep(.25,.37,min(a.x,a.y)));
                float sign;
                if (_Glyph < .5)
                {
                    float prism = max(a.x * .76 + a.y - .58, a.x - .45);
                    float split = Stroke(p.x + p.y * .52, 0, .046, .019) * (1.0 - smoothstep(.27,.54,a.y));
                    sign = max(Stroke(prism, 0, .064, .026), split);
                }
                else if (_Glyph < 1.5)
                {
                    float obelisk = max(a.x + .18 * max(0.0, p.y) - .29,
                        max(-p.y - .59, p.y + a.x * .92 - .68));
                    float facets = max(Stroke(p.x, 0, .038, .018) * (1.0 - smoothstep(.30,.55,a.y)),
                        Stroke(p.y + p.x * .37, -.22, .038, .017) * (1.0 - smoothstep(.16,.28,a.x)));
                    sign = max(Stroke(obelisk, 0, .055, .019), facets * .64);
                }
                else if (_Glyph < 3.5 || _Glyph > 4.5)
                {
                    float bevel = _Glyph > 2.5 && _Glyph < 3.5 ? p.x * .31 : 0.0;
                    float chevron = p.y + a.x * .88 + bevel;
                    sign = max(Stroke(chevron,.39,.052,.020), Stroke(chevron,.04,.047,.020) * .70)
                        * (1.0 - smoothstep(.40,.57,a.x));
                }
                else
                {
                    sign = max(Stroke(diamond,.64,.047,.024), Stroke(diamond,.36,.037,.022));
                }
                return max(sign, brackets * .71);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.ground;
                float2 halfSize = _Footprint.xy;
                float r = length(p);
                float outer = halfSize.x;
                float inner = _Telegraph.z;
                float arcCos = _Footprint.w;
                bool box = _Telegraph.w > .5;
                bool sector = !box && arcCos > -.9999;
                bool front = inner > .001;
                float2 margins = halfSize - abs(p);
                float side = p.y * _Footprint.z - abs(p.x) * arcCos;
                float radial = outer - r;
                if (front) radial = min(radial, r - inner);
                float distance = box ? min(margins.x, margins.y) : (sector ? min(radial, side) : radial);
                float aa = clamp(fwidth(distance) * .58, .003, .052);
                clip(distance);

                float angle = box ? 0 : atan2(p.x, p.y + .00001);
                float track = angle * clamp(round(outer * 5.2), 8.0, 38.0) / TWO_PI;
                if (box) track = lerp(p.x, p.y, step(margins.x, margins.y)) * 1.55;
                else if (sector && side < radial) track = r * 1.59;

                float largeArea = smoothstep(4,16,outer);
                float width = min(lerp(.28,.46,largeArea), min(halfSize.x, halfSize.y) * .31);
                if (front) width = min(width, (outer - inner) * .38);
                float edgeWidth = min(lerp(.048,.073,largeArea), width * .26);
                float rim = Stroke(distance, edgeWidth, edgeWidth * .74, aa * .72);
                float slate = 1.0 - smoothstep(width * .89, width + aa, distance);
                float cell = abs(frac(track + .5) - .5) * 2.0;
                float panel = (1.0 - smoothstep(.79,.95,cell)) * Stroke(distance, width * .59, width * .26, aa * .6);
                float inlay = Stroke(distance, width * (.61 + .31 * cell), .013, aa * .58) *
                    (1.0 - smoothstep(.81,.96,cell));
                float lozenge = 1.0 - smoothstep(width * .15, width * .15 + aa,
                    cell * width + abs(distance - width * .64));

                float progress = saturate(_Telegraph.x);
                float active = _Telegraph.y;
                float reach = box ? halfSize.y * 2.0 : outer;
                float ahead = box ? p.y + halfSize.y : r;
                float envelope = smoothstep(.04,.19,progress) * (1.0 - smoothstep(.89,1.0,progress));
                float wave = Stroke(ahead, reach * progress, .044, aa) * envelope;
                float glyph = 0;
                bool beam = !front && !box && _Glyph > 4.5;
                if (!front && box)
                {
                    float arrow = frac((p.y + halfSize.y + abs(p.x) * .77) / .87);
                    glyph = Stroke(arrow,.50,.053,.026) * (1.0 - smoothstep(.39,.71,abs(p.x) / halfSize.x));
                }
                else if (!front)
                {
                    float2 mark = p;
                    if (sector) mark.y -= outer * .54;
                    mark /= clamp(outer * (sector ? .27 : .53), .22, 1.32);
                    if (dot(mark, mark) < 1.48) glyph = Glyph(mark);
                    if (beam)
                    {
                        float halfAngle = atan2(_Footprint.z, arcCos);
                        float sweep = lerp(-halfAngle, halfAngle, lerp(.026,.974,progress * _Motion));
                        wave = Stroke(angle, sweep, .029, .009) * smoothstep(.16,.42,r);
                    }
                }
                wave *= (beam ? 1.0 : _Motion) * (1.0 - active);
                float etch = Stroke(frac(dot(p,float2(2.34,-1.53))), .5, .024, .019);
                half3 edge = lerp(_WarningColor.rgb, _ImpactColor.rgb, active);
                half3 color = lerp(_SlateColor.rgb, _VeinColor.rgb, saturate(etch * .16 + wave * .62));
                color = lerp(color, _SlateColor.rgb * .52, slate * .93);
                color = lerp(color, _BronzeColor.rgb, panel * .79);
                color = lerp(color, _VeinColor.rgb, inlay * .91);
                color = lerp(color, edge, saturate(rim + lozenge * .86 + glyph * (.62 + .15 * progress) +
                    (beam ? wave * .48 : 0.0)));
                float fill = lerp(.16, .085, smoothstep(3, 12, outer)) + progress * .052 + active * .061;
                float alpha = fill + slate * .46 + rim * .64 + panel * .14 + inlay * .13 +
                    lozenge * .30 + wave * (beam ? .32 : .19) + glyph * .43;
                return half4(color, smoothstep(0, aa, distance) * saturate(alpha));
            }
            ENDHLSL
        }
    }
}
