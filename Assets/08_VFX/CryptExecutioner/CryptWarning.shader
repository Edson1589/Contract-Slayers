Shader "Contract Slayers/Crypt/Warning"
{
    Properties
    {
        [HDR] _CueColor ("Boundary", Color) = (1,.54,.28,1)
        _Obsidian ("Carved stone", Color) = (.048,.026,.080,1)
        _Etching ("Violet inlay", Color) = (.42,.22,.64,1)
        [NoScaleOffset] _CryptPatterns ("Stone and spectral filaments", 2D) = "gray" {}
        [HideInInspector] _Footprint ("Half size and sector sine/cosine", Vector) = (1,1,0,-1)
        [HideInInspector] _Cue ("Progress, active, footprint and sigil", Vector) = (0,0,0,4)
        [HideInInspector] _Motion ("Decorative motion", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+4" "RenderType"="Transparent" }
        Pass
        {
            Name "Necromantic ground warning"
            ZWrite Off
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_CryptPatterns);
            SAMPLER(sampler_CryptPatterns);
            CBUFFER_START(UnityPerMaterial)
                half4 _CueColor, _Obsidian, _Etching;
                float4 _Footprint, _Cue;
                float _Motion;
            CBUFFER_END

            struct Attributes { float3 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 ground : TEXCOORD0; float2 world : TEXCOORD1; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 world = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(world);
                output.ground = input.positionOS.xz * (2 * _Footprint.xy);
                output.world = world.xz;
                return output;
            }

            float Stroke(float value, float center, float width, float aa)
            {
                return 1 - smoothstep(max(0, width - aa), width + aa, abs(value - center));
            }

            float Finger(float2 p, float reach, float bend)
            {
                float t = saturate(p.y / reach);
                float taper = lerp(.052, .028, t);
                float joints = smoothstep(.069, .115, abs(frac(t * 2.75 + .17) - .5));
                return Stroke(p.x - p.y * bend, 0, taper, .020) * joints *
                    smoothstep(-.035, .035, p.y) * (1 - smoothstep(reach - .065, reach, p.y));
            }

            float Hand(float2 p)
            {
                float palm = Stroke(abs(p.x) * .96 + abs(p.y + .12) * .70, .30, .051, .021);
                float knuckles = Stroke(p.y - .07 + p.x * p.x * .43, 0, .039, .022) *
                    (1 - smoothstep(.25, .34, abs(p.x)));
                float fingers = max(
                    max(Finger(p + float2(.23, -.12), .59, -.22), Finger(p + float2(.073, -.17), .68, -.055)),
                    max(Finger(p - float2(.092, .15), .60, .10), Finger(p - float2(.244, .09), .48, .29)));
                float2 thumb = float2(.74 * p.x + .67 * p.y, -.67 * p.x + .74 * p.y) + float2(.115, .32);
                float wrist = Stroke(abs(p.x + p.y * .08), .105, .035, .020) *
                    smoothstep(-.78, -.67, p.y) * (1 - smoothstep(-.51, -.36, p.y));
                return max(max(palm, knuckles * .75), max(max(fingers, Finger(thumb, .42, -.08)), wrist));
            }

            float Skull(float2 p)
            {
                float dome = length((p - float2(0, .14)) * float2(1, .86)) - .53;
                float jaw = max(abs(p.x) + p.y * -.29 - .46, max(-p.y - .62, p.y + .04));
                float outline = Stroke(min(dome, jaw), 0, .056, .024);
                float eye = Stroke(abs(abs(p.x) - .23) + abs(p.y - .14) * .87, .135, .039, .019);
                float teeth = Stroke(p.y, -.43, .061, .021) * step(abs(p.x), .27) *
                    smoothstep(.082, .163, abs(frac(p.x * 5) - .5));
                return max(outline, max(eye, teeth));
            }

            float Cut(float2 p)
            {
                float sweep = p.y - .21 + p.x * .27 + p.x * p.x * .60;
                float taper = 1 - smoothstep(.55, .96, abs(p.x));
                return max(Stroke(sweep, 0, .083 * taper, .025),
                    Stroke(sweep, -.235, .036, .022) * .68) * taper;
            }

            float Mark(float2 p, float kind)
            {
                float2 a = abs(p);
                float diamond = a.x + a.y * .77;
                if (kind < .5 || (kind > 5.5 && kind < 6.5)) return Cut(p);
                if (kind < 1.5)
                {
                    float tip = Stroke(p.y + a.x * 1.7, .68, .064, .023) * (1 - smoothstep(.27, .45, a.x));
                    float spine = Stroke(p.x, 0, .064, .024) * smoothstep(-.65, -.54, p.y) * (1 - smoothstep(.45, .58, p.y));
                    float guard = Stroke(p.y, -.29, .055, .024) * (1 - smoothstep(.29, .43, a.x));
                    return max(tip, max(spine, guard));
                }
                if (kind < 2.5)
                {
                    float blade = Stroke(max(a.x + p.y * .39 - .54,
                        max(p.y + a.x * .20 - .45, -.27 - p.y)), 0, .070, .026);
                    float haft = Stroke(p.x, 0, .062, .023) * smoothstep(-.76, -.62, p.y) * (1 - smoothstep(-.19, -.05, p.y));
                    return max(blade, haft);
                }
                if (kind < 3.5)
                {
                    float sentence = Stroke(diamond, .68, .061, .025) * smoothstep(.06, .14, a.x);
                    return max(sentence, Cut(p * 1.37) * .85);
                }
                if (kind < 4.5) return Hand(p);
                if (kind < 5.5) return Skull(p);
                if (kind < 7.5)
                    return max(Cut((p + float2(.24, .12)) * 1.47), Cut((p - float2(.24,.12)) * 1.47) * .73);
                float seal = Stroke(diamond, .65, .052, .023) * (1 - smoothstep(.25,.38,min(a.x, a.y)));
                return max(seal, Stroke(length(p), kind < 8.5 ? .26 : .39, .042, .023));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.ground;
                float2 halfSize = _Footprint.xy;
                float radius = length(p);
                float radial = halfSize.x - radius;
                float2 margins = halfSize - abs(p);
                float side = p.y * _Footprint.z - abs(p.x) * _Footprint.w;
                bool lane = _Cue.z > 1.5;
                bool sector = !lane && _Cue.z > .5;
                float distance = lane ? min(margins.x, margins.y) : (sector ? min(radial, side) : radial);
                float aa = clamp(fwidth(distance) * .62, .004, .055);
                clip(distance);

                float kind = _Cue.w;
                float silent = step(7.5, kind);
                float progress = saturate(_Cue.x);
                float active = _Cue.y;
                float time = _Time.y * _Motion;
                float angle = atan2(p.x, p.y + .00001);
                float track = angle * clamp(round(halfSize.x * 9), 8, 38) / TWO_PI;
                if (lane) track = lerp(p.x, p.y, step(margins.x, margins.y)) * 1.55;
                else if (sector && side < radial) track = radius * 1.72;

                half3 grain = SAMPLE_TEXTURE2D(_CryptPatterns, sampler_CryptPatterns, input.world * .36).rgb;
                float width = min(lerp(.26, .39, smoothstep(1.5, 5, halfSize.x)) * (1 - silent * .24),
                    min(halfSize.x, halfSize.y) * .29);
                float cell = abs(frac(track + .5) - .5) * 2;
                float edgeWidth = width * .12;
                float rim = Stroke(distance, edgeWidth, edgeWidth * .67, aa);
                float plate = 1 - smoothstep(width * .81, width, distance);
                float panel = Stroke(distance, width * .60, width * .26, aa * .70) * (1 - smoothstep(.79, .94, cell));
                float arch = Stroke(distance, width * (.49 + .39 * (1 - cell)), width * .055, aa * .60) *
                    (1 - smoothstep(.81, .97, cell));
                float pin = Stroke(distance, width * .39, width * .082, aa * .65) * (1 - smoothstep(.082, .20, cell));
                float inner = Stroke(distance, width * 1.15, width * .038, aa * .46) * (1 - smoothstep(.57, .88, cell));

                float reach = lane ? halfSize.y * 2 : halfSize.x;
                float front = lane ? p.y + halfSize.y : radius;
                float phase = silent > .5 ? 1 - progress : progress;
                float wave = Stroke(front, reach * phase, min(.052, reach * .075), aa) *
                    smoothstep(.06, .17, progress) * (1 - smoothstep(.93, 1, progress)) * (1 - active);
                float wake = 1 - smoothstep(-.02, .14, front / reach - progress);
                float seam = Stroke(frac(dot(input.world, float2(.87, -.51)) + grain.r * 1.62), .50, .024, .029) *
                    smoothstep(.37, .70, grain.b) * (.78 + .22 * sin(time * 3.1 + grain.r * 8));

                float glyph = 0;
                if (lane)
                {
                    float cross = abs(p.x) / halfSize.x;
                    float trackY = p.y * .83;
                    float pitch = frac(trackY + cross * (kind > 5.5 ? .42 : .23) - time * (kind > 5.5 ? .15 : 0));
                    glyph = Stroke(pitch, .47, .038, .027) * (1 - smoothstep(.50, .80, cross));
                    if (kind < 5.5) glyph *= .32 + .68 * step(.4, frac(trackY * .5));
                }
                else
                {
                    float2 mark = p - float2(0, sector ? halfSize.x * .58 : 0);
                    float glyphSize = halfSize.x * (sector ? .23 : .54);
                    if (sector) glyphSize *= lerp(.53, 1, saturate(_Footprint.z * 1.6));
                    mark /= clamp(glyphSize, .24, 1.12);
                    if (dot(mark, mark) < 1.25) glyph = Mark(mark, kind);
                }

                half3 patina = lerp(_Obsidian.rgb * .68, _Obsidian.rgb * 1.31, grain.r);
                half3 color = lerp(patina, _Etching.rgb, seam * (.21 + .30 * active) + wave * .50);
                color = lerp(color, patina * .62, plate * .85);
                color = lerp(color, _Etching.rgb * .69 + patina * .66, panel * .76);
                color = lerp(color, _Etching.rgb, saturate(arch * .81 + inner * .72));
                half3 inlay = lerp(_Etching.rgb * 1.18, _CueColor.rgb, .34 + active * .25);
                color = lerp(color, inlay, saturate(glyph * .94 + pin * .76));
                half3 edge = lerp(_CueColor.rgb, _CueColor.rgb * 1.04 + .20, .23 + active * .32);
                color = lerp(color, edge, rim * (1 - silent * .27));

                float fill = (lerp(.11, .068, smoothstep(2, 6, halfSize.x)) + wake * .08 + active * .054) * (1 - silent * .57);
                float alpha = fill + plate * .44 + panel * .15 + rim * .45 + arch * .14 + inner * .16 +
                    glyph * (.42 + .16 * active) + pin * .18 + seam * .055 + wave * .24;
                return half4(color, smoothstep(0, aa, distance) * saturate(alpha));
            }
            ENDHLSL
        }
    }
}
