// Desert ground shader (DesertTerrain): a more realistic sand than the toon blocks.
// - Matte sand lit with a soft, contrasted diffuse (the dunes read from far away).
// - Wind ripples drawn in the normal, across the wind, fading on slip faces and with distance.
// - Glitter: tiny grains catching the sun, and a soft sheen towards the light.
// - Rock on steep slopes and where the terrain says so (vertex red), packed earth in the
//   oasis (vertex green). World-space textures: no UVs needed.
// Receives URP shadows, additional lights (Forward and Forward+), SSAO and fog.
Shader "JuJu/DesertSand"
{
    Properties
    {
        [Header(Sand)]
        _SandColor ("Sand colour", Color) = (0.86, 0.66, 0.45, 1)
        _SandShadowColor ("Sand colour in the lee", Color) = (0.78, 0.55, 0.38, 1)
        _SandMap ("Sand variation (grey)", 2D) = "grey" {}
        _SandMapSize ("Variation size (m)", Float) = 9
        _Contrast ("Dune contrast", Range(0, 1)) = 0.7

        [Header(Ripples)]
        _RippleWavelength ("Ripple wavelength (m)", Float) = 0.45
        _RippleStrength ("Ripple strength", Range(0, 1)) = 0.38
        _RippleFade ("Ripple fade distance (m)", Float) = 45
        _WindAngle ("Wind angle (deg)", Float) = 25

        [Header(Sparkle)]
        _SheenColor ("Sheen colour", Color) = (1, 0.9, 0.75, 1)
        _SheenStrength ("Sheen strength", Range(0, 1)) = 0.25
        _GlitterStrength ("Glitter strength", Range(0, 4)) = 1.2
        _GlitterDensity ("Glitter grains per metre", Float) = 9

        [Header(Rock and oasis)]
        _RockMap ("Rock texture", 2D) = "white" {}
        _RockColor ("Rock colour", Color) = (0.62, 0.45, 0.33, 1)
        _RockMapSize ("Rock texture size (m)", Float) = 5
        _SteepRock ("Slope turning to rock (normal y)", Range(0.3, 0.95)) = 0.62
        _OasisColor ("Oasis earth colour", Color) = (0.6, 0.52, 0.34, 1)

        [Header(Light)]
        _AmbientStrength ("Ambient (sky) strength", Range(0, 2)) = 0.5
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _SandColor;
            half4 _SandShadowColor;
            float4 _SandMap_ST;
            float _SandMapSize;
            half _Contrast;
            float _RippleWavelength;
            half _RippleStrength;
            float _RippleFade;
            float _WindAngle;
            half4 _SheenColor;
            half _SheenStrength;
            half _GlitterStrength;
            float _GlitterDensity;
            float4 _RockMap_ST;
            half4 _RockColor;
            float _RockMapSize;
            half _SteepRock;
            half4 _OasisColor;
            half _AmbientStrength;
        CBUFFER_END

        TEXTURE2D(_SandMap);
        SAMPLER(sampler_SandMap);
        TEXTURE2D(_RockMap);
        SAMPLER(sampler_RockMap);
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_LAYERS
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half4 color : TEXCOORD2;
                half fogFactor : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs positions = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = positions.positionCS;
                output.positionWS = positions.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.color = input.color;
                output.fogFactor = ComputeFogFactor(positions.positionCS.z);
                return output;
            }

            bool LightsThisMesh(Light light)
            {
                #if defined(_LIGHT_LAYERS)
                return IsMatchingLightLayer(light.layerMask, GetMeshRenderingLayer());
                #else
                return true;
                #endif
            }

            half3 SampleRock(float3 positionWS, half3 normalWS)
            {
                float3 p = positionWS / max(_RockMapSize, 0.01);
                half3 w = pow(abs(normalWS), 4.0h);
                w /= (w.x + w.y + w.z);
                return (SAMPLE_TEXTURE2D(_RockMap, sampler_RockMap, p.zy).rgb * w.x
                      + SAMPLE_TEXTURE2D(_RockMap, sampler_RockMap, p.xz).rgb * w.y
                      + SAMPLE_TEXTURE2D(_RockMap, sampler_RockMap, p.xy).rgb * w.z);
            }

            // Cheap hash: one random value per glitter cell (frac first: stays random far from the origin)
            float Hash(float2 p)
            {
                float3 p3 = frac(p.xyx * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            // Soft, contrasted sand diffuse: flattening the normal before the dot product
            // makes the dune shapes stand out instead of the flat sand washing out
            half SandDiffuse(half3 normalWS, half3 lightDir)
            {
                half3 n = normalize(normalWS * half3(1.0h, 1.0h - _Contrast * 0.7h, 1.0h));
                return saturate(dot(n, lightDir) * 0.85h + 0.15h);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 positionWS = input.positionWS;
                half3 geomNormal = normalize(input.normalWS);
                half3 viewWS = GetWorldSpaceNormalizeViewDir(positionWS);
                float distance = length(GetCameraPositionWS() - positionWS);

                half rockMask = saturate(input.color.r + smoothstep(_SteepRock + 0.06h, _SteepRock - 0.06h, geomNormal.y));
                half oasisMask = saturate(input.color.g) * (1.0h - rockMask);
                half sandMask = 1.0h - max(rockMask, oasisMask);

                // ----- Wind ripples, across the wind; none on slip faces nor far away -----
                float angle = radians(_WindAngle);
                float2 wind = float2(cos(angle), sin(angle));
                float wobble = SAMPLE_TEXTURE2D(_SandMap, sampler_SandMap, positionWS.xz * 0.05).r;
                float phase = dot(positionWS.xz, wind) / _RippleWavelength + wobble * 6.0;
                float pixel = fwidth(phase);                                  // ripples per pixel
                half rippleFade = saturate(1.0h - distance / _RippleFade) * saturate(1.5h - pixel * 2.0h);
                rippleFade *= smoothstep(0.8h, 0.95h, geomNormal.y) * sandMask;
                // Asymmetric ripple (slow rise, sharp drop), its slope gives the normal tilt
                float f = frac(phase);
                float slope = f < 0.7 ? 1.0 / 0.7 : -1.0 / 0.3;
                slope *= sin(f * PI) * 0.6 + 0.4;
                half3 normalWS = normalize(geomNormal - half3(wind.x, 0.0h, wind.y) * slope * _RippleStrength * 0.6h * rippleFade);

                // ----- Albedo -----
                half variation = SAMPLE_TEXTURE2D(_SandMap, sampler_SandMap, positionWS.xz / _SandMapSize).r;
                half variation2 = SAMPLE_TEXTURE2D(_SandMap, sampler_SandMap, positionWS.xz / (_SandMapSize * 9.0)).r;
                half3 sand = _SandColor.rgb * lerp(0.9h, 1.08h, variation) * lerp(0.92h, 1.06h, variation2);
                half3 rock = SampleRock(positionWS, geomNormal) * _RockColor.rgb;
                half3 earth = _OasisColor.rgb * lerp(0.85h, 1.1h, variation);
                half3 albedo = sand * sandMask + rock * rockMask + earth * oasisMask;

                // ----- Main light -----
                float4 shadowCoord = TransformWorldToShadowCoord(positionWS);
                Light mainLight = GetMainLight(shadowCoord, positionWS, half4(1, 1, 1, 1));
                half3 color = 0;
                InputData inputData = (InputData)0;
                inputData.positionWS = positionWS;
                inputData.normalWS = normalWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);

                half3 ambient = SampleSH(normalWS) * _AmbientStrength;
                half directOcclusion = 1.0h;
                #if defined(_SCREEN_SPACE_OCCLUSION)
                AmbientOcclusionFactor occlusion = GetScreenSpaceAmbientOcclusion(inputData.normalizedScreenSpaceUV);
                ambient *= occlusion.indirectAmbientOcclusion;
                directOcclusion = occlusion.directAmbientOcclusion;
                #endif

                if (LightsThisMesh(mainLight))
                {
                    half shadow = mainLight.shadowAttenuation * directOcclusion;
                    half diffuse = lerp(saturate(dot(normalWS, mainLight.direction)), SandDiffuse(normalWS, mainLight.direction), sandMask);
                    half lit = diffuse * shadow;
                    // The sand in the lee is a warmer, deeper tone, not just darker
                    half3 tint = lerp(_SandShadowColor.rgb / max(_SandColor.rgb, 0.01h), half3(1, 1, 1), saturate(lit * 1.5h));
                    color += albedo * lerp(half3(1, 1, 1), tint, sandMask) * mainLight.color * lit;

                    // Sheen: the sand brightens looking towards the sun (grazing light on the grains)
                    half3 halfDir = normalize(mainLight.direction + viewWS);
                    half sheen = pow(saturate(dot(normalWS, halfDir)), 12.0h) * _SheenStrength;
                    color += _SheenColor.rgb * mainLight.color * sheen * shadow * sandMask;

                    // Glitter: a few grains per cell, each with its own tiny mirror
                    float2 grid = positionWS.xz * _GlitterDensity;
                    float2 cell = floor(grid);
                    float r = Hash(cell);
                    // One small round grain near a random spot of the cell (dots, not streaks)
                    float2 spot = float2(Hash(cell + 7.0), Hash(cell + 11.0)) * 0.6 + 0.2;
                    half grainShape = 1.0h - smoothstep(0.08h, 0.14h, length(grid - cell - spot));
                    float3 grain = normalize(float3(Hash(cell + 17.0) - 0.5, 0.6, Hash(cell + 31.0) - 0.5));
                    half glint = pow(saturate(dot(grain, halfDir)), 120.0) * step(0.7, r) * grainShape;
                    half glitterFade = saturate(1.0h - distance / 20.0h);
                    color += mainLight.color * glint * _GlitterStrength * shadow * sandMask * glitterFade;
                }

                // ----- Additional lights (torches) -----
                #if defined(_ADDITIONAL_LIGHTS)
                uint lightCount = GetAdditionalLightsCount();
                #if USE_CLUSTER_LIGHT_LOOP
                for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); lightIndex++)
                {
                    Light extra = GetAdditionalLight(lightIndex, positionWS, half4(1, 1, 1, 1));
                    if (LightsThisMesh(extra))
                        color += albedo * extra.color * saturate(dot(normalWS, extra.direction)) * extra.distanceAttenuation * extra.shadowAttenuation;
                }
                #endif
                LIGHT_LOOP_BEGIN(lightCount)
                    Light extra = GetAdditionalLight(lightIndex, positionWS, half4(1, 1, 1, 1));
                    if (LightsThisMesh(extra))
                        color += albedo * extra.color * saturate(dot(normalWS, extra.direction)) * extra.distanceAttenuation * extra.shadowAttenuation;
                LIGHT_LOOP_END
                #endif

                color += albedo * ambient;
                color = MixFog(color, input.fogFactor);
                return half4(color, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            float4 Vert(Attributes input) : SV_POSITION
            {
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirection = normalize(_LightPosition - positionWS);
                #else
                float3 lightDirection = _LightDirection;
                #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirection));
                return ApplyShadowClamping(positionCS);
            }

            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            float4 Vert(float4 positionOS : POSITION) : SV_POSITION
            {
                return TransformObjectToHClip(positionOS.xyz);
            }

            half Frag(float4 positionCS : SV_POSITION) : SV_Target { return positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 normalWS = normalize(input.normalWS);
                #if defined(_GBUFFER_NORMALS_OCT)
                float2 octNormal = PackNormalOctQuadEncode(normalWS);
                return half4(PackFloat2To888(saturate(octNormal * 0.5 + 0.5)), 0.0);
                #else
                return half4(normalWS, 0.0);
                #endif
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
