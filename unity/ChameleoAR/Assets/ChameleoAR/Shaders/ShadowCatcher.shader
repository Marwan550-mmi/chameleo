// Sol réel : ne montre que l'ombre des caméléons.
Shader "ChameleoAR/ShadowCatcher"
{
    Properties { _Strength("Force", Range(0,1)) = 0.5 }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-100" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha ZWrite Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial) half _Strength; CBUFFER_END
            struct V { float4 p : SV_POSITION; float3 w : TEXCOORD0; };
            V vert(float4 p : POSITION) { V o; o.w = TransformObjectToWorld(p.xyz); o.p = TransformWorldToHClip(o.w); return o; }
            half4 frag(V i) : SV_Target { return half4(0, 0.02, 0.02, (1 - MainLightRealtimeShadow(TransformWorldToShadowCoord(i.w))) * _Strength); }
            ENDHLSL
        }
    }
}
