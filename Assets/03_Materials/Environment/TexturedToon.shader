Shader "Contract Slayers/Environment/Textured Toon"
{
    Properties
    {
        [MainTexture] _BaseMap ("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1,1,1,1)
        _ShadeColor ("Shadow Tint", Color) = (0.58,0.65,0.72,1)
        _OutlineColor ("Ink", Color) = (0.016,0.019,0.025,1)
        _OutlineWidth ("Silhouette Ink Width", Range(0, 0.12)) = 0.026
        _CreaseStrength ("Grazing Ink", Range(0, 1)) = 0.18
        _PaintStrength ("Painted Tones", Range(0, 1)) = 0.30
        _LightThreshold ("Light Band", Range(-0.2, 0.75)) = 0.18
        _BandSoftness ("Band Softness", Range(0.018, 0.22)) = 0.062
        _Metallic ("Metallic Highlight", Range(0, 1)) = 0
        _Smoothness ("Highlight Hardness", Range(0, 1)) = 0.35
        [HDR] _EmissionColor ("Emission Color", Color) = (0,0,0,1)
        [NoScaleOffset] _EmissionMap ("Emission Mask", 2D) = "white" {}
        _Wind ("Wind (m)", Range(0, 0.38)) = 0
        [Toggle(_WORLD_PAINT)] _WorldPaint ("World-Space Paint", Float) = 0
        [NoScaleOffset] _SurfacePaintMap ("Stone / Timber / Soil Paint", 2D) = "gray" {}
        _SurfaceChannel ("Paint Channel Weights", Vector) = (1,0,0,0)
        _SurfaceScale ("Paint Tiles Per Meter", Float) = 0.34
        _WearTint ("Painted Wear Color", Color) = (0.5,0.5,0.5,1)
        _Wear ("Painted Wear", Range(0, 1)) = 0.55
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" "RenderType"="Opaque" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "EnvironmentSurface.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);
        TEXTURE2D(_EmissionMap);
        SAMPLER(sampler_EmissionMap);
        TEXTURE2D(_SurfacePaintMap);
        SAMPLER(sampler_SurfacePaintMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor, _ShadeColor, _OutlineColor, _EmissionColor;
            float _OutlineWidth, _CreaseStrength, _Wind;
            half _PaintStrength, _LightThreshold, _BandSoftness, _Metallic, _Smoothness;
            half4 _SurfaceChannel, _WearTint;
            float _SurfaceScale;
            half _Wear;
        CBUFFER_END

        struct Attributes
        {
            float3 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float2 uv : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            half3 normalWS : TEXCOORD1;
            float2 uv : TEXCOORD2;
            half fog : TEXCOORD3;
            UNITY_VERTEX_OUTPUT_STEREO
        };

        float3 DeformWorldPosition(float3 positionOS)
        {
            float3 deformed;
            EnvironmentMotion_float(positionOS, TransformObjectToWorld(positionOS), _Wind, 0.0, _Time.y, deformed);
            return TransformObjectToWorld(deformed);
        }

        Varyings SurfaceVertex(Attributes input)
        {
            Varyings output;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
            output.positionWS = DeformWorldPosition(input.positionOS);
            output.normalWS = TransformObjectToWorldNormal(input.normalOS);
            output.positionCS = TransformWorldToHClip(output.positionWS);
            output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
            output.fog = ComputeFogFactor(output.positionCS.z);
            return output;
        }
        ENDHLSL

        Pass
        {
            Name "Toon"
            Tags { "LightMode"="UniversalForward" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex SurfaceVertex
            #pragma fragment SurfaceFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma shader_feature_local_fragment _EMISSION
            #pragma shader_feature_local_fragment _WORLD_PAINT
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            #if defined(_WORLD_PAINT)
                half3 SampleWorldPaint(float3 position, half3 normal, half3 baseColor)
                {
                    float3 uv = position * _SurfaceScale;
                    half3 weight = abs(normal);
                    weight *= weight;
                    weight *= weight;
                    weight /= max(dot(weight, half3(1, 1, 1)), 0.001);
                    half3 paint = SAMPLE_TEXTURE2D(_SurfacePaintMap, sampler_SurfacePaintMap, uv.zy).rgb * weight.x
                        + SAMPLE_TEXTURE2D(_SurfacePaintMap, sampler_SurfacePaintMap, uv.xz).rgb * weight.y
                        + SAMPLE_TEXTURE2D(_SurfacePaintMap, sampler_SurfacePaintMap, uv.xy).rgb * weight.z;
                    half value = dot(paint, _SurfaceChannel.rgb);
                    return lerp(baseColor, _WearTint.rgb, smoothstep(0.48, 0.84, value) * _Wear)
                        * lerp(0.82, 1.10, smoothstep(0.12, 0.82, value));
                }
            #endif

            half4 SurfaceFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half3 normal = NormalizeNormalPerPixel(input.normalWS);
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb * _BaseColor.rgb;
                #if defined(_WORLD_PAINT)
                    albedo = SampleWorldPaint(input.positionWS, normal, albedo);
                #endif
                albedo = EnvironmentPaint(albedo, _PaintStrength);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 shadowCoord = ComputeScreenPos(TransformWorldToHClip(input.positionWS));
                #else
                    float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                #endif
                Light key = GetMainLight(shadowCoord);
                half facing = dot(normal, key.direction);
                half lightBand = smoothstep(_LightThreshold - _BandSoftness, _LightThreshold + _BandSoftness, facing)
                    * key.shadowAttenuation;
                half brightBand = smoothstep(0.65 - _BandSoftness, 0.65 + _BandSoftness, facing) * lightBand;
                half3 indirect = max(SampleSH(normal), half3(0.29, 0.30, 0.33));
                half3 illumination = indirect * lerp(_ShadeColor.rgb, 1.0, lightBand)
                    + key.color * (lightBand * 0.51 + brightBand * 0.24);

                #if defined(_ADDITIONAL_LIGHTS)
                    InputData inputData = (InputData)0;
                    inputData.positionWS = input.positionWS;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                    uint pixelLightCount = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(pixelLightCount)
                        Light fill = GetAdditionalLight(lightIndex, input.positionWS);
                        illumination += fill.color * fill.distanceAttenuation * smoothstep(-0.05, 0.65, dot(normal, fill.direction));
                    LIGHT_LOOP_END
                #endif

                half3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half3 halfDirection = SafeNormalize(key.direction + view);
                half facet = smoothstep(lerp(0.63, 0.90, _Smoothness), lerp(0.76, 0.97, _Smoothness), dot(normal, halfDirection));
                half3 specular = key.color * facet * _Metallic * lightBand * lerp(0.28, 0.65, albedo);
                half angle = abs(dot(normal, view));
                half crease = (1.0 - smoothstep(0.06, 0.31, angle)) * _CreaseStrength;
                half width = min(_OutlineWidth * 12.0, 0.40);
                half pixelWidth = min(fwidth(angle), 0.065);
                half rim = (1.0 - smoothstep(width * 0.36, width + pixelWidth + 0.001, angle))
                    * saturate(_OutlineWidth * 125.0);
                half ink = max(crease, rim);
                #if defined(_WORLD_PAINT)
                    ink *= lerp(1.0, 0.28, smoothstep(0.55, 0.95, normal.y));
                #endif
                half3 color = lerp(albedo * illumination + specular, _OutlineColor.rgb, ink);
                #if defined(_EMISSION)
                    color += SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, input.uv).rgb * _EmissionColor.rgb;
                #endif
                return half4(MixFog(color, input.fog), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex ShadowVertex
            #pragma fragment DepthFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection, _LightPosition;

            float4 ShadowVertex(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 world = DeformWorldPosition(input.positionOS);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 direction = normalize(_LightPosition - world);
                #else
                    float3 direction = _LightDirection;
                #endif
                float3 normal = TransformObjectToWorldNormal(input.normalOS);
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(world, normal, direction)));
            }

            half4 DepthFragment() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            ZWrite On

            HLSLPROGRAM
            #pragma vertex SurfaceVertex
            #pragma fragment DepthFragment
            #pragma multi_compile_instancing
            half4 DepthFragment(Varyings input) : SV_Target { return input.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormalsOnly" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex SurfaceVertex
            #pragma fragment NormalFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT

            half4 NormalFragment(Varyings input) : SV_Target
            {
                float3 normal = NormalizeNormalPerPixel(input.normalWS);
                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 encoded = saturate(PackNormalOctQuadEncode(normal) * 0.5 + 0.5);
                    return half4(PackFloat2To888(encoded), 0);
                #else
                    return half4(normal, 0);
                #endif
            }
            ENDHLSL
        }
    }
}
