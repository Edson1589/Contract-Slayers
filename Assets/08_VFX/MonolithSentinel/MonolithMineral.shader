Shader "ContractSlayers/Monolith Mineral"
{
    Properties
    {
        [Enum(Wave,0,Vein,1,Beam,2,Crystal,3,Fissure,4,Slate,5,ArmorBand,6)] _Mode ("Geometry", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 0
        [HDR] _Tint ("Mineral color", Color) = (.14,.95,.76,1)
        _Control ("Opacity, glow, reveal or inner radius, arc", Vector) = (1,1,.62,360)
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }

        Pass
        {
            Name "Mineral"
            Blend One OneMinusSrcAlpha
            Cull [_Cull]
            ZWrite Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Tint, _Control;
                float _Mode;
            CBUFFER_END

            struct Attributes { float3 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                float3 fissurePosition : TEXCOORD3;
                float3 fissureNormal : TEXCOORD4;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                if (_Mode < .5 || _Mode > 5.5)
                {
                    float angle = radians((input.uv.x - .5) * _Control.w);
                    float radius = lerp(_Control.z, 1.0, input.uv.y);
                    input.positionOS.xz = float2(sin(angle), cos(angle)) * radius;
                    input.positionOS.y = sin(input.uv.y * PI) * (_Mode < .5 ? .032 : .009);
                }
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionWS = TransformObjectToWorld(input.positionOS);
                output.fissurePosition = 0;
                output.fissureNormal = 0;
                if (_Mode > 3.5 && _Mode < 4.5)
                {
                    // The Sentinel's stone plates have no UVs. Keep the pattern attached to each piece.
                    float4x4 model = GetObjectToWorldMatrix();
                    float3 worldScale = float3(length(model._m00_m10_m20), length(model._m01_m11_m21), length(model._m02_m12_m22));
                    output.fissurePosition = input.positionOS * worldScale;
                    output.fissureNormal = input.normalOS;
                    output.positionWS += output.normalWS * .009;
                }
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.uv = input.uv;
                return output;
            }

            float2 Hash2(float2 p)
            {
                p = frac(p * float2(.1031, .11369));
                p += dot(p, p.yx + 19.19);
                return frac(float2(p.x * p.y, (p.x + p.y) * p.x));
            }

            float Noise(float2 p)
            {
                float2 cell = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash2(cell).x, Hash2(cell + float2(1,0)).x, f.x),
                            lerp(Hash2(cell + float2(0,1)).x, Hash2(cell + 1.0).x, f.x), f.y);
            }

            float Crevices(float2 p)
            {
                float2 cell = floor(p), within = frac(p);
                float d1 = 8.0, d2 = 8.0;
                [unroll] for (int y = -1; y <= 1; ++y)
                {
                    [unroll] for (int x = -1; x <= 1; ++x)
                    {
                        float2 offset = float2(x,y);
                        float2 delta = offset + lerp(.17,.83,Hash2(cell + offset)) - within;
                        float distance2 = dot(delta, delta);
                        d2 = min(d2, max(d1, distance2));
                        d1 = min(d1, distance2);
                    }
                }
                return d2 - d1;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float flow = _Time.y;
                float opacity;
                half3 tint = _Tint.rgb;
                half gain = _Control.y;

                if (_Mode < .5)
                {
                    float grit = Noise(float2(uv.x * 71.0, uv.y * 5.0 - flow * 3.9));
                    float crest = 1.0 - smoothstep(.04,.17,abs(uv.y - .72 + .14 * (grit - .5)));
                    float trail = 1.0 - smoothstep(.035,.16,abs(uv.y - .30 - .061 * grit));
                    float rim = smoothstep(0.0,.22,uv.y) * (1.0 - smoothstep(.82,1.0,uv.y));
                    float ends = _Control.w > 359.0 ? 1.0 : smoothstep(0.0,.031,min(uv.x,1.0 - uv.x));
                    opacity = rim * ends * (.72 * crest + .26 * trail * grit + .20 * grit);
                    tint = lerp(tint * .48, tint + half3(.12,.10,.06), crest);
                }
                else if (_Mode < 1.5)
                {
                    float patch = Noise(float2(uv.y * 38, uv.x * 2.5));
                    float cross = abs(uv.x * 2.0 - 1.0 + .21 * (patch - .5));
                    float edge = 1.0 - smoothstep(.13,1.0,cross);
                    float hot = (1.0 - smoothstep(.07,.34,cross)) * (.52 + .48 * patch);
                    float growth = smoothstep(-.025,.052,_Control.z - uv.y);
                    float glint = .79 + .21 * sin(uv.y * 26.0 - flow * 9.0 + patch * 3.6);
                    opacity = edge * growth * glint;
                    tint = lerp(tint * .50, tint + half3(.13,.10,.09), hot);
                }
                else if (_Mode < 2.5)
                {
                    float grain = Noise(float2(uv.x * 24.0 + flow * 1.4, uv.y * 27.0 - flow * 6.1));
                    float curls = .5 + .5 * sin(uv.x * 37.7 + uv.y * 22.0 - flow * 15.0 + grain * 4.1);
                    float filament = smoothstep(.43,.95,curls) * lerp(.49,1.0,grain);
                    float cap = smoothstep(0.0,.032,uv.y) * (1.0 - smoothstep(.961,1.0,uv.y));
                    opacity = cap * (.33 + filament * .63);
                    tint = lerp(tint * .52, tint + half3(.15,.13,.12), filament);
                }
                else if (_Mode < 3.5)
                {
                    half3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                    half glancing = 1.0h - abs(dot(normalize(input.normalWS), view));
                    float slant = uv.y * 13.3 + uv.x * 4.1 - flow * 1.2;
                    float strip = smoothstep(.32,.49,abs(frac(slant) - .5));
                    opacity = .47 + .46 * glancing;
                    tint = lerp(tint * .51, tint + half3(.18,.23,.21), saturate(glancing + .36 * strip));
                }
                else if (_Mode < 4.5)
                {
                    float3 axis = abs(input.fissureNormal);
                    float3 local = input.fissurePosition * 2.8;
                    float2 p = axis.x >= max(axis.y, axis.z) ? local.zy : axis.y >= axis.z ? local.xz : local.xy;
                    float warp = Noise(p * 1.27) - .5;
                    float cleft = Crevices(p + float2(warp * .48, -warp * .63));
                    float thickness = lerp(.127,.077,_Control.z);
                    float edge = 1.0 - smoothstep(.011,thickness,cleft);
                    float hot = 1.0 - smoothstep(0.0,thickness * .42,cleft);
                    float pulse = .63 + .37 * sin(flow * 4.1 - local.y * 3.3 + warp * 5.0);
                    opacity = edge * edge * pulse * lerp(.43,1.0,smoothstep(-.34,.24,warp));
                    tint = lerp(tint * .6, tint + half3(.14,.23,.18), hot);
                }
                else if (_Mode < 5.5)
                {
                    half facing = dot(normalize(input.normalWS), half3(-.28,.85,.43));
                    half light = .38 + smoothstep(.14,.25,facing) * .32 + smoothstep(.59,.71,facing) * .28;
                    half facet = Noise(uv * 7.0) * .13 + .87;
                    opacity = 1.0;
                    tint *= light * facet;
                }
                else
                {
                    float segment = abs(frac(uv.x * 12.0) - .5);
                    float bevel = abs(uv.y - .5);
                    float plate = 1.0 - smoothstep(.32, .46, segment + max(0.0, bevel - .28) * .83);
                    float edge = 1.0 - smoothstep(.018, .10, abs(bevel - .29));
                    float inlay = 1.0 - smoothstep(.018, .09, abs(uv.y - .5));
                    float rim = 1.0 - smoothstep(.40, .49, bevel);
                    opacity = rim * plate * (.33 + .52 * edge + .45 * inlay);
                    tint = lerp(tint * .52, tint + half3(.13,.17,.12), max(edge, inlay));
                }

                opacity *= _Control.x * _Tint.a;
                clip(opacity - .007);
                return half4(tint * gain * opacity, opacity);
            }
            ENDHLSL
        }
    }
}
