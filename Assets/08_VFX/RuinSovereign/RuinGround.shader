Shader "Contract Slayers/Ruin/Ground"
{
    Properties
    {
        [NoScaleOffset] _RuinFlow ("Linear Flow, Veins, Specks", 2D) = "gray" {}
        [HDR] _Tint ("Danger Color", Color) = (1,.48,.14,1)
        [HDR] _Edge ("Boundary Color", Color) = (1,.82,.44,1)
        [HideInInspector] _Footprint ("Half Extents, Sine, Cosine", Vector) = (1,1,0,-1)
        [HideInInspector] _Rule ("Inner Radius, Corridor Half Width, Motion", Vector) = (0,0,1,0)
        [HideInInspector] _Control ("Opacity, Charge, Impact, Pattern", Vector) = (.6,0,0,0)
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
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_RuinFlow);
            SAMPLER(sampler_RuinFlow);
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint, _Edge;
                float4 _Footprint, _Rule, _Control;
            CBUFFER_END

            // GroundPattern in SovereignIndicators.Telegraphs.cs.
            static const int Lane = 1, Meteor = 2, Fracture = 3, Vortex = 4, Collapse = 5, Pulse = 6, Finale = 7, Echo = 8;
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

            float Stroke(float distance, float width, float aa)
            {
                return 1 - smoothstep(width, width + aa, abs(distance));
            }

            float Crest(float2 p, float aa)
            {
                float x = abs(p.x);
                float diamond = Stroke(x + abs(p.y - .19) * .78 - .30, .026, aa);
                float arms = Stroke(p.y - x * .88 + .49, .035, aa) * (1 - smoothstep(.67, .83, x));
                float tip = Stroke(p.y - x * 1.35 + .72, .026, aa) * (1 - smoothstep(.35, .45, x));
                return max(diamond, max(arms, tip));
            }

            float GroundSigil(float2 p, float r, float angle, float aa, int pattern, bool sector)
            {
                float radius = _Footprint.x;
                if (pattern == Vortex)
                {
                    float spiral = frac(angle * 3 + r / radius * 1.58) - .5;
                    return Stroke(spiral, .045, .028) * smoothstep(.16, .32, r / radius) *
                        (1 - smoothstep(.74, .96, r / radius));
                }
                if (pattern == Pulse)
                {
                    float rings = frac(r / 1.16) - .5;
                    return Stroke(rings, .016, aa * .78) * smoothstep(.11, .36, frac(angle * 24)) * .64;
                }

                float size = clamp(radius * .42, .22, pattern == Finale ? 2.4 : 1.23);
                if (pattern == Collapse)
                {
                    p.y = abs(p.y) - lerp(_Rule.y, radius, .52);
                    size = clamp((radius - _Rule.y) * .38, .15, 1.2);
                }
                else if (sector) p.y -= radius * .56;
                float2 q = p / size;
                float markAA = min(.088, aa / size);
                if (pattern == Meteor)
                {
                    float brackets = Stroke(length(q) - .71, .028, markAA) *
                        smoothstep(.29, .43, min(abs(q.x), abs(q.y)));
                    return max(brackets, Stroke(abs(q.x) + abs(q.y) - .40, .044, markAA));
                }
                if (pattern == Fracture)
                {
                    float split = q.x - q.y * .34 + abs(q.y + .12) * .74;
                    float shard = Stroke(split, .045, markAA) * (1 - smoothstep(.65, .86, abs(q.y)));
                    return max(shard, Stroke(abs(q.x) + abs(q.y) * .79 - .71, .024, markAA) * .52);
                }
                return Crest(q, markAA);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                int pattern = (int)_Control.w;
                bool box = pattern == Lane;
                bool sector = !box && _Footprint.w > -.9999;
                float2 halfSize = _Footprint.xy;
                float2 p = input.local * halfSize;
                float2 margins = halfSize - abs(p);
                float r = length(p);
                float radial = halfSize.x - r;
                if (_Rule.x > 0) radial = min(radial, r - _Rule.x);
                float side = p.y * _Footprint.z - abs(p.x) * _Footprint.w;
                float split = abs(p.y) - _Rule.y;
                float distance = box ? min(margins.x, margins.y) : radial;
                if (sector) distance = min(distance, side);
                if (pattern == Collapse) distance = min(distance, split);
                float aa = clamp(fwidth(distance) * .64, .003, .058);
                clip(distance);
                float coverage = smoothstep(0, aa, distance);

                if (pattern == Echo)
                {
                    float highlight = Stroke(halfSize.x - r - .036, .044, aa);
                    half3 echo = MixFog(lerp(_Tint.rgb, _Edge.rgb, highlight), input.fog);
                    return half4(echo, coverage * saturate(_Control.x * (.20 + highlight * .56)));
                }

                float large = smoothstep(3.5, 12, halfSize.x);
                float frameWidth = min(lerp(.22, .42, large), min(halfSize.x, halfSize.y) * .43);
                if (_Rule.x > 0) frameWidth = min(frameWidth, (halfSize.x - _Rule.x) * .40);
                float rimWidth = min(lerp(.026, .062, large), frameWidth * .23);
                float rim = Stroke(distance - rimWidth * .73, rimWidth * .56, aa * .88);
                float frame = 1 - smoothstep(frameWidth * .80, frameWidth + aa, distance);

                float angle = box ? 0 : atan2(p.x, p.y + .00001) / TWO_PI;
                float track = angle * clamp(round(halfSize.x * 6), 10, 64);
                if (box) track = (margins.x < margins.y ? p.y : p.x) * 1.44;
                else if (sector && side < radial) track = r * 1.36;
                else if (pattern == Collapse && split < radial) track = p.x * 1.36;
                float cell = abs(frac(track + .5) - .5) * 2;
                float plate = Stroke(distance - frameWidth * .62, frameWidth * .24, aa) * (1 - smoothstep(.77, .98, cell));
                float engraving = Stroke(distance - frameWidth * (.56 + cell * .26), .011, aa * .63) *
                    (1 - smoothstep(.73, .95, cell));
                float diamond = Stroke(cell * frameWidth + abs(distance - frameWidth * .58), frameWidth * .21, aa * .66);

                float charge = saturate(_Control.y);
                float active = _Control.z;
                float elapsed = pattern == Vortex ? 1 - charge : charge;
                float along = box ? p.y + halfSize.y : r;
                float reach = box ? halfSize.y * 2 : halfSize.x;
                float surge = Stroke(along - reach * elapsed, box ? .14 : .087, aa * 1.9) *
                    smoothstep(.02, .17, charge) * (1 - smoothstep(.9, 1, charge)) * _Rule.z * (1 - active);
                float glyph = 0;
                if (box && active < .5)
                {
                    float x = abs(input.local.x);
                    float spacing = clamp(halfSize.x * 2.77, .92, 1.48);
                    float row = frac(along / spacing) - .50;
                    float arrow = Stroke(row + x * .37, .038, aa / spacing) * (1 - smoothstep(.49, .71, x));
                    float tip = Stroke(x + abs(row - .22) * 2.4 - .176, .034, aa / spacing);
                    glyph = max(arrow, tip * .82);
                }
                else if (!box && _Rule.x <= 0)
                    glyph = GroundSigil(p, r, angle, aa, pattern, sector);

                half3 grain = SAMPLE_TEXTURE2D(_RuinFlow, sampler_RuinFlow, p * .31).rgb;
                float veins = (1 - smoothstep(.16, .42, grain.g)) * (.22 + .37 * charge);
                half3 garnet = lerp(half3(.073, .023, .044), half3(.34, .041, .079),
                    saturate(.22 + grain.r * .31 + veins + surge * .32 + active * .29));
                half3 color = lerp(garnet, half3(.028, .013, .028), frame * .91);
                color = lerp(color, lerp(half3(.38, .177, .055), _Tint.rgb * .52, .45), plate * .81);
                color = lerp(color, _Tint.rgb, saturate(engraving * .61 + glyph * (.71 + charge * .19) + surge * .48));
                color = lerp(color, _Edge.rgb, saturate(rim + diamond * .91 + glyph * surge * .44));
                float fill = (box ? .21 : lerp(.22, .12, large)) + charge * .045 + active * .065;
                float alpha = fill + frame * .35 + rim * .61 + plate * .10 + engraving * .14 +
                    diamond * .24 + glyph * .47 + surge * .29;
                return half4(MixFog(color, input.fog), coverage * saturate(alpha * _Control.x));
            }
            ENDHLSL
        }
    }
}
