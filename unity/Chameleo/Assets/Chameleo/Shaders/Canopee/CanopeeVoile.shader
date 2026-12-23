// Voiles de la map 4 : rais de lumière (additifs) et embruns (fondus). L'opacité vient du sommet ; des poussières y dérivent.
Shader "Chameleo/Canopee/Voile"
{
    Properties
    {
        [HDR] _Color ("Couleur", Color) = (1, 1, 1, 1)
        _Dust ("Poussières", Range(0, 1)) = 0.5
        _Soft ("Fondu de tranche", Range(0, 1)) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _Dst ("Fusion", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha [_Dst]
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "CanopeeCommun.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Dust, _Soft, _Dst;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; half4 color : TEXCOORD2; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float dust = CanopeeNoise(i.positionWS.xy * 0.9 + float2(_Time.y * 0.15, -_Time.y * 0.1)) * 0.6 + CanopeeNoise(i.positionWS.zy * 2.7 - _Time.y * 0.2) * 0.4;
                float facing = abs(dot(normalize(i.normalWS), GetWorldSpaceNormalizeViewDir(i.positionWS)));
                half a = i.color.a * _Color.a * lerp(1, dust * 1.4, _Dust) * lerp(1, smoothstep(0.15, 0.85, facing), _Soft);
                return half4(i.color.rgb * _Color.rgb, saturate(a));
            }
            ENDHLSL
        }
    }
}
