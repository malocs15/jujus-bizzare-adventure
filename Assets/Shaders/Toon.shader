// JuJu toon shader (S3-X4): one shader for the whole game, so assets from different sources
// look like they belong together (section 4.12 of the plan).
// - Light in flat bands (cel shading) with a coloured shadow tint instead of black.
// - Textured: _BaseMap is multiplied by _BaseColor (the grid wants fully textured objects).
// - Thin rim light on the lit side, optional emission.
// - Ink outline: second pass drawing the back faces pushed out along the normals.
// Receives and casts URP shadows, works with additional lights (Forward and Forward+), light
// layers, light cookies and SSAO.
// Keep Depth Priming off in the renderer: with it, URP draws SRPDefaultUnlit passes with
// ZTest Equal and the outline would disappear.
Shader "JuJu/Toon"
{
    Properties
    {
        [MainTexture] _BaseMap ("Texture", 2D) = "white" {}
        [MainColor] _BaseColor ("Color", Color) = (1, 1, 1, 1)
        [Toggle] _WorldMapping ("World-space mapping (big level blocks)", Float) = 0
        _WorldTextureSize ("World texture size (m)", Float) = 4

        [Header(Cel shading)]
        _ShadowColor ("Shadow tint", Color) = (0.55, 0.5, 0.68, 1)
        _Bands ("Light bands", Range(1, 4)) = 2
        _BandSoftness ("Band edge softness", Range(0.001, 0.3)) = 0.06
        _AmbientStrength ("Ambient (sky) strength", Range(0, 1)) = 0.35

        [Header(Rim light)]
        _RimColor ("Rim color", Color) = (1, 1, 1, 1)
        _RimStrength ("Rim strength", Range(0, 1)) = 0.2
        _RimWidth ("Rim width", Range(0, 1)) = 0.25

        [Header(Emission)]
        [HDR] _EmissionColor ("Emission", Color) = (0, 0, 0, 1)

        [Header(Outline)]
        _OutlineColor ("Outline color", Color) = (0.08, 0.06, 0.1, 1)
        _OutlineWidth ("Outline width (m)", Range(0, 0.05)) = 0.012
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _WorldMapping;
            float _WorldTextureSize;
            half4 _ShadowColor;
            half _Bands;
            half _BandSoftness;
            half _AmbientStrength;
            half4 _RimColor;
            half _RimStrength;
            half _RimWidth;
            half4 _EmissionColor;
            half4 _OutlineColor;
            float _OutlineWidth;
        CBUFFER_END

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);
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
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                half fogFactor : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                VertexPositionInputs positions = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = positions.positionCS;
                output.positionWS = positions.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.fogFactor = ComputeFogFactor(positions.positionCS.z);
                return output;
            }

            // 0..1 light amount -> _Bands flat tones (0 = full shadow tint, 1 = fully lit), soft edges
            half Cel(half amount)
            {
                half bands = max(1.0h, round(_Bands));
                half scaled = saturate(amount) * bands;
                half level = floor(scaled) + smoothstep(1.0h - _BandSoftness, 1.0h, frac(scaled));
                return saturate(level / max(bands - 1.0h, 1.0h));
            }

            bool LightsThisMesh(Light light)
            {
                #if defined(_LIGHT_LAYERS)
                return IsMatchingLightLayer(light.layerMask, GetMeshRenderingLayer());
                #else
                return true;
                #endif
            }

            half3 ShadeLight(Light light, half3 normalWS)
            {
                half amount = saturate(dot(normalWS, light.direction)) * light.shadowAttenuation * light.distanceAttenuation;
                return light.color * lerp(_ShadowColor.rgb, half3(1.0h, 1.0h, 1.0h), Cel(amount));
            }

            // Triplanar sampling in world space: the texture keeps the same size on a 60 m block
            // and on a 1 m one, whatever the mesh UVs (the level is made of stretched cubes)
            half4 SampleWorld(float3 positionWS, half3 normalWS)
            {
                float3 p = positionWS / max(_WorldTextureSize, 0.01);
                half3 w = pow(abs(normalWS), 4.0h);
                w /= (w.x + w.y + w.z);
                return SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, p.zy) * w.x
                     + SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, p.xz) * w.y
                     + SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, p.xy) * w.z;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                half3 normalWS = normalize(input.normalWS);
                half4 texel;
                [branch] if (_WorldMapping > 0.5h) texel = SampleWorld(input.positionWS, normalWS);   // 3 reads only when on
                else texel = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half4 albedo = texel * _BaseColor;
                half3 viewWS = GetWorldSpaceNormalizeViewDir(input.positionWS);

                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord, input.positionWS, half4(1, 1, 1, 1));   // applies the cookie
                half3 light = 0;
                half mainAmount = 0;
                if (LightsThisMesh(mainLight))
                {
                    light = ShadeLight(mainLight, normalWS);
                    mainAmount = Cel(saturate(dot(normalWS, mainLight.direction)) * mainLight.shadowAttenuation);
                }

                // Additional lights (torches, Stand aura...): same bands, no shadow tint below them
                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalWS = normalWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                #if defined(_ADDITIONAL_LIGHTS)
                uint lightCount = GetAdditionalLightsCount();
                #if USE_CLUSTER_LIGHT_LOOP
                for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); lightIndex++)
                {
                    Light extra = GetAdditionalLight(lightIndex, input.positionWS, half4(1, 1, 1, 1));
                    if (LightsThisMesh(extra))
                        light += extra.color * Cel(saturate(dot(normalWS, extra.direction)) * extra.distanceAttenuation * extra.shadowAttenuation);
                }
                #endif
                LIGHT_LOOP_BEGIN(lightCount)
                    Light extra = GetAdditionalLight(lightIndex, input.positionWS, half4(1, 1, 1, 1));
                    if (LightsThisMesh(extra))
                        light += extra.color * Cel(saturate(dot(normalWS, extra.direction)) * extra.distanceAttenuation * extra.shadowAttenuation);
                LIGHT_LOOP_END
                #endif

                half3 ambient = SampleSH(normalWS) * _AmbientStrength;
                #if defined(_SCREEN_SPACE_OCCLUSION)
                AmbientOcclusionFactor occlusion = GetScreenSpaceAmbientOcclusion(inputData.normalizedScreenSpaceUV);
                ambient *= occlusion.indirectAmbientOcclusion;
                light *= occlusion.directAmbientOcclusion;
                #endif
                half3 color = albedo.rgb * (light + ambient);

                // Rim: a thin bright edge, only where the main light reaches
                half rim = smoothstep(1.0h - _RimWidth, 1.0h - _RimWidth + 0.05h, 1.0h - saturate(dot(normalWS, viewWS)));
                color += _RimColor.rgb * rim * _RimStrength * mainAmount;

                color += _EmissionColor.rgb;
                color = MixFog(color, input.fogFactor);
                return half4(color, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half fogFactor : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                // Back faces pushed out along the world normal: a constant width in metres
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = normalize(TransformObjectToWorldNormal(input.normalOS));
                output.positionCS = TransformWorldToHClip(positionWS + normalWS * _OutlineWidth);
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                return half4(MixFog(_OutlineColor.rgb, input.fogFactor), 1.0h);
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
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 Vert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirection = normalize(_LightPosition - positionWS);
                #else
                float3 lightDirection = _LightDirection;
                #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirection));
                return ApplyShadowClamping(positionCS);   // only clamps for directional lights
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
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 Vert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                return TransformObjectToHClip(input.positionOS.xyz);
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
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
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
