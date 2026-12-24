// Tient la place de deux shaders d'URP que le jeu n'utilise jamais et que WebGL 2 refuse (« not supported ») : la vue de débogage HDR et le
// fondu des LOD par stencil (réglage non choisi). Branché dans Assets/Settings/UniversalRenderPipelineGlobalSettings.asset
// (m_HdrDebugViewPS, m_StencilDitherMaskSeedPS). Pour utiliser l'un des deux, remettre le shader d'origine.
Shader "Hidden/Chameleo/PasseInutilisee"
{
    SubShader
    {
        Pass
        {
            ZWrite Off
            ZTest Always
            ColorMask 0
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"

            float4 Vert(uint id : SV_VertexID) : SV_POSITION { return GetFullScreenTriangleVertexPosition(id); }
            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
