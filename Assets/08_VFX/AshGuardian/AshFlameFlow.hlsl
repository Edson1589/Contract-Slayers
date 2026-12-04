#ifndef CONTRACT_SLAYERS_ASH_FLAME_FLOW
#define CONTRACT_SLAYERS_ASH_FLAME_FLOW

void AshFlame_float(float2 UV, UnityTexture2D Flow, float4 BodyTint, float4 HotTint,
    float Fade, float PhaseSeed, float Erode, float Time, out float3 Color, out float Alpha)
{
    float2 scroll = UV * float2(1.65, .95) + float2(PhaseSeed, -Time * .81);
    float3 grain = SAMPLE_TEXTURE2D(Flow.tex, Flow.samplerstate, scroll).rgb;
    float2 curl = float2(scroll.x * 2.25 + (grain.g - .50) * .74, scroll.y * 1.7 - Time * .32);
    float detail = SAMPLE_TEXTURE2D(Flow.tex, Flow.samplerstate, curl).g;
    float mask = grain.r * .66 + detail * .28 + grain.b * .06;
    float edge = smoothstep(.16 + Erode * .32 + UV.y * .13, .59 + UV.y * .19, mask);
    float roots = smoothstep(0, .11, UV.y);
    float tips = 1 - smoothstep(.55, 1, UV.y);
    float heat = smoothstep(.29, .72, mask + (1.0 - UV.y) * .19);
    float band = smoothstep(.20, .36, heat) * .45 + smoothstep(.58, .73, heat) * .55;
    Color = lerp(BodyTint.rgb, HotTint.rgb, band * (.85 - UV.y * .55));
    Alpha = edge * Fade * BodyTint.a * roots * tips;
}

#endif
