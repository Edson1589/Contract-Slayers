#ifndef CONTRACT_SLAYERS_ENVIRONMENT_SURFACE_INCLUDED
#define CONTRACT_SLAYERS_ENVIRONMENT_SURFACE_INCLUDED

float EnvironmentHash(float3 coordinate)
{
    coordinate = frac(coordinate * 0.3183099 + float3(0.13, 0.37, 0.71));
    coordinate *= 17.0;
    return frac(coordinate.x * coordinate.y * coordinate.z * (coordinate.x + coordinate.y + coordinate.z));
}

float EnvironmentNoise(float3 coordinate)
{
    float3 cell = floor(coordinate);
    float3 blend = frac(coordinate);
    blend = blend * blend * (3.0 - 2.0 * blend);

    float bottomNear = lerp(EnvironmentHash(cell), EnvironmentHash(cell + float3(1, 0, 0)), blend.x);
    float topNear = lerp(EnvironmentHash(cell + float3(0, 1, 0)), EnvironmentHash(cell + float3(1, 1, 0)), blend.x);
    float bottomFar = lerp(EnvironmentHash(cell + float3(0, 0, 1)), EnvironmentHash(cell + float3(1, 0, 1)), blend.x);
    float topFar = lerp(EnvironmentHash(cell + float3(0, 1, 1)), EnvironmentHash(cell + 1.0), blend.x);
    return lerp(lerp(bottomNear, topNear, blend.y), lerp(bottomFar, topFar, blend.y), blend.z);
}

half3 EnvironmentPaint(half3 color, half strength)
{
    half value = sqrt(max(dot(color, half3(0.2126, 0.7152, 0.0722)), 0.0));
    half band = floor(value * 9.0 + 0.5) / 9.0;
    half ratio = (band * band + 0.018) / (value * value + 0.018);
    return color * lerp(1.0, clamp(ratio, 0.67, 1.38), strength);
}

void EnvironmentSurface_float(float3 World, float4 Base, float4 WearTint, float Scale, float Wear,
    float4 Glow, float Pulse, float Flow, float Time, out float3 Albedo, out float3 Emission)
{
    float3 surface = World * max(Scale, 0.01);
    surface.xz += float2(0.17, -0.08) * Time * Flow;
    float mottling = EnvironmentNoise(surface);
    float grain = EnvironmentNoise(surface * 5.6);
    float stain = smoothstep(0.32, 0.72, mottling + (grain - 0.5) * 0.2);
    float vein = 1.0 - smoothstep(0.026, 0.082, abs(mottling + grain * 0.075 - 0.55));
    float blend = saturate(Wear * (stain * 0.82 + vein * 0.18));
    half3 painted = lerp(Base.rgb, WearTint.rgb, blend) * (0.94 + grain * 0.12);
    Albedo = EnvironmentPaint(painted, 0.36);

    float glowMask = lerp(1.0, saturate(vein + stain * 0.24), saturate(Flow));
    float breath = lerp(1.0, 0.68 + 0.32 * sin(Time * 1.18 + dot(World, float3(0.67, 0.15, 0.31))), Pulse);
    Emission = Glow.rgb * glowMask * breath;
}

void EnvironmentMotion_float(float3 Position, float3 World, float Wind, float Drift, float Time,
    out float3 Deformed)
{
    float phase = Time * 1.3 + World.x * 0.29 + World.z * 0.19;
    float bend = Wind * saturate(max(World.y, 0.0) * 0.22);
    float3 offset = float3(sin(phase) * bend,
        sin(Time * 0.72 + World.x * 0.57 + World.z * 0.23) * Drift,
        cos(phase * 0.86) * bend);
    Deformed = Position + TransformWorldToObjectDir(offset, false);
}

#endif
