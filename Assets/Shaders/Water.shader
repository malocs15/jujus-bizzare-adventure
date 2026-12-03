// Living water (Geb's claw, the water wall): transparent, bends what is behind it, catches the
// sun on its moving surface, and turns murky with sand near the ground.
// _WaterTime is the shader clock: scripts feed it with WorldTime so the time stop freezes the
// water too (falls back to _Time when no script sets it). _GroundY: world height of the sand.
// Needs the Opaque Texture of the URP asset (on in PC_RPAsset).
Shader "JuJu/Water"
{
    Properties
    {
        _DeepColor ("Deep colour", Color) = (0.06, 0.28, 0.55, 0.65)
        _ShallowColor ("Shallow colour", Color) = (0.2, 0.58, 0.88, 0.38)
        _MurkColor ("Sandy water colour", Color) = (0.62, 0.52, 0.36, 0.95)
        _MurkHeight ("Sandy band height (m)", Float) = 0.5
        _Refraction ("Refraction strength", Range(0, 0.2)) = 0.08
        _WaveScale ("Surface ripples per metre", Float) = 2.2
        _WaveSpeed ("Ripple speed", Float) = 1.6
        _WaveStrength ("Ripple strength", Range(0, 1)) = 0.35
        _Wobble ("Vertex wobble (m)", Range(0, 0.1)) = 0.025
        _Specular ("Sun glint", Range(0, 8)) = 5
        _Gloss ("Glint sharpness", Range(8, 512)) = 90
        _FresnelColor ("Edge colour", Color) = (0.6, 0.85, 1, 1)
        _FresnelPower ("Edge width", Range(0.5, 8)) = 3
        [HideInInspector] _WaterTime ("Water time", Float) = -1
        [HideInInspector] _GroundY ("Ground height", Float) = -1000
    }

    SubShader
    {
        // First of the transparent queue: it writes its colour opaque (refraction done here) and its depth,
        // so particles drawn after it sort against it instead of being painted over
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-499" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _DeepColor;
                half4 _ShallowColor;
                half4 _MurkColor;
                float _MurkHeight;
                half _Refraction;
                float _WaveScale;
                float _WaveSpeed;
                half _WaveStrength;
                float _Wobble;
                half _Specular;
                half _Gloss;
                half4 _FresnelColor;
                half _FresnelPower;
                float _WaterTime;
                float _GroundY;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 screenPos : TEXCOORD2;
                half fogFactor : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float Clock() { return _WaterTime >= 0.0 ? _WaterTime : _Time.y; }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = normalize(TransformObjectToWorldNormal(input.normalOS));
                // Water flowing up the shape: bulges travel along the surface
                float t = Clock();
                float wave = sin(positionWS.y * 7.0 - t * 6.0 + positionWS.x * 2.0) * 0.6
                           + sin(positionWS.y * 13.0 - t * 9.0 + positionWS.z * 3.0) * 0.4;
                positionWS += normalWS * wave * _Wobble;
                output.positionWS = positionWS;
                output.normalWS = normalWS;
                output.positionCS = TransformWorldToHClip(positionWS);
                output.screenPos = ComputeScreenPos(output.positionCS);
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            // Moving ripples: three crossing sine trains, their slope tilts the normal
            float3 Ripples(float3 p, float t)
            {
                float3 grad = 0;
                float3 dirs[3] = { float3(1, 0.6, 0.2), float3(-0.4, 1, 0.7), float3(0.3, -0.5, 1) };
                [unroll] for (int i = 0; i < 3; i++)
                {
                    float3 d = normalize(dirs[i]);
                    float phase = dot(p, d) * _WaveScale * (1.0 + i * 0.7) - t * _WaveSpeed * (1.0 + i * 0.4);
                    grad += d * cos(phase) / (1.0 + i);
                }
                return grad;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float t = Clock();
                float3 positionWS = input.positionWS;
                half3 viewWS = GetWorldSpaceNormalizeViewDir(positionWS);
                half3 normalWS = normalize(input.normalWS);
                float3 grad = Ripples(positionWS, t);
                normalWS = normalize(normalWS - (grad - normalWS * dot(grad, normalWS)) * _WaveStrength);

                // What is behind, bent by the surface
                float2 screenUV = input.screenPos.xy / input.screenPos.w;
                half3 normalVS = TransformWorldToViewDir(normalWS);
                float2 refractUV = screenUV + normalVS.xy * _Refraction;
                half3 behind = SampleSceneColor(refractUV) * half3(0.55h, 0.82h, 1.0h);   // seen through water

                half facing = saturate(dot(normalWS, viewWS));
                half fresnel = pow(1.0h - facing, _FresnelPower);
                half4 body = lerp(_ShallowColor, _DeepColor, (1.0h - facing) * 0.6h);

                // Sandy, cloudy water right above the ground
                half murk = _GroundY > -999.0 ? saturate(1.0 - (positionWS.y - _GroundY) / max(_MurkHeight, 0.01)) : 0.0h;
                body = lerp(body, _MurkColor, murk);

                half3 color = lerp(behind, body.rgb, body.a);

                float4 shadowCoord = TransformWorldToShadowCoord(positionWS);
                Light sun = GetMainLight(shadowCoord);
                half lit = saturate(dot(normalWS, sun.direction)) * 0.5h + 0.5h;
                color *= lerp(0.75h, 1.0h, lit);
                half3 halfDir = normalize(sun.direction + viewWS);
                half glint = pow(saturate(dot(normalWS, halfDir)), _Gloss) * _Specular * sun.shadowAttenuation;
                color += sun.color * glint;
                color = lerp(color, _FresnelColor.rgb * SampleSH(reflect(-viewWS, normalWS)), fresnel * 0.45h);

                // The scene behind is already in the colour (refraction): written opaque
                color = MixFog(color, input.fogFactor);
                return half4(color, 1.0h);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
