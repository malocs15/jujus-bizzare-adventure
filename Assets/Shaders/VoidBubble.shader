// Vanilla Ice's bubble: an almost black sphere with a bright violet edge and slow swirls.
Shader "Level2/VoidBubble"
{
    Properties
    {
        [HDR] _RimColor ("Edge", Color) = (1.6, 0.35, 3.2, 1)
        _CoreColor ("Core", Color) = (0.07, 0.0, 0.14, 1)
        _RimPower ("Edge sharpness", Range(0.5, 6)) = 1.8
        _Swirl ("Swirl strength", Range(0, 1)) = 0.35
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _RimColor;
            float4 _CoreColor;
            float _RimPower;
            float _Swirl;
        CBUFFER_END

        struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
        struct Varyings { float4 positionCS : SV_POSITION; float3 positionOS : TEXCOORD0; float3 positionWS : TEXCOORD1; float3 normalWS : TEXCOORD2; };

        Varyings Vert(Attributes v)
        {
            Varyings o;
            o.positionOS = v.positionOS.xyz;
            o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
            o.positionCS = TransformWorldToHClip(o.positionWS);
            o.normalWS = TransformObjectToWorldNormal(v.normalOS);
            return o;
        }
        ENDHLSL

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings i) : SV_Target
            {
                float3 view = normalize(GetWorldSpaceViewDir(i.positionWS));
                float rim = pow(1 - saturate(dot(normalize(i.normalWS), view)), _RimPower);
                float3 p = i.positionOS * 9;
                float wave = sin(p.y * 1.5 + sin(p.x + _Time.y * 2) * 1.5 + sin(p.z - _Time.y * 1.4) * 1.5 - _Time.y * 3);
                float swirl = pow(saturate(wave), 4) * _Swirl;
                return half4(_CoreColor.rgb + _RimColor.rgb * saturate(rim + swirl), 1);
            }
            ENDHLSL
        }

        // Depth and normals, so that the light shafts and the ambient occlusion see the bubble
        Pass
        {
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half Frag(Varyings i) : SV_Target { return i.positionCS.z; }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings i) : SV_Target { return half4(normalize(i.normalWS), 0); }
            ENDHLSL
        }
    }
}
