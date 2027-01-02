// Traîne de pluie sous l'orage, au loin : un rideau pâle et incliné, rayé de gouttes, qui s'efface sur ses bords.
Shader "Chameleo/Archipel/Averse"
{
    Properties { _Force ("Force", Range(0, 1)) = 0.5 }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "ArchipelCommun.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Force;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionWS.x += (v.uv.y - 1) * 14;                     // le vent la couche
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = v.uv;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float2 u = i.uv;
                half veil = ArcNoise(float2(u.x * 9 + _Time.y * 0.05, u.y * 0.8)) * 0.6 + ArcNoise(float2(u.x * 34, u.y * 1.6 + _Time.y * 0.9)) * 0.4;
                half edge = smoothstep(0, 0.28, u.x) * smoothstep(1, 0.72, u.x) * smoothstep(1, 0.8, u.y) * smoothstep(0, 0.25, u.y);
                half3 col = ArcHorizon(normalize(i.positionWS - _WorldSpaceCameraPos)) * half3(0.66, 0.62, 0.92) + ArcEclair(i.positionWS, 60) * half3(0.5, 0.45, 0.8);
                return half4(col, saturate(smoothstep(0.25, 0.85, veil) * edge * _Force * (1 - 0.8 * _ArchipelCalme)));
            }
            ENDHLSL
        }
    }
}
