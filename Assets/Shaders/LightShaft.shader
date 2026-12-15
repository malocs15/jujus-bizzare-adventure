// A ray of light in dusty air: a transparent sheet that only adds light.
// uv.x goes across the ray (soft edges), uv.y along it (fades out with distance).
Shader "Level2/LightShaft"
{
    Properties
    {
        [HDR] _BaseColor ("Color", Color) = (0.4, 0.6, 1, 1)
        _Fade ("Fade along the ray", Range(0.5, 4)) = 1.5
        _SoftDistance ("Soft contact with walls (m)", Float) = 0.8
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float _Fade;
                float _SoftDistance;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float2 uv : TEXCOORD2; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 toCamera = GetWorldSpaceViewDir(i.positionWS);
                float across = smoothstep(0, 0.45, i.uv.x) * smoothstep(0, 0.45, 1 - i.uv.x);
                float along = pow(saturate(1 - i.uv.y), _Fade);
                float facing = abs(dot(normalize(i.normalWS), normalize(toCamera)));   // a sheet seen from the side disappears

                // Fade where the sheet touches a surface, and right in front of the camera
                float sceneDepth = LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.positionCS)), _ZBufferParams);
                float soft = saturate((sceneDepth - i.positionCS.w) / _SoftDistance) * saturate((length(toCamera) - 0.5) / 2);

                return half4(_BaseColor.rgb * across * along * facing * facing * soft, 0);
            }
            ENDHLSL
        }
    }
}
