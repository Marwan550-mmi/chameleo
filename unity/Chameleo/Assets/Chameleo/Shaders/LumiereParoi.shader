Shader "Chameleo/Lumiere Paroi"
{
    // Lumière des cristaux, des cascades et de la lave sur les parois de la grotte : copie des facettes éclairées, couleur calculée par sommet
    // à la construction. Elle multiplie la roche : la matière reste visible.
    Properties
    {
        _Force ("Force", Range(0, 14)) = 12
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-41" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float _Force;
        CBUFFER_END
        struct Entree { float4 position : POSITION; half4 color : COLOR; };
        struct Sortie { float4 position : SV_POSITION; half3 color : COLOR; float fog : TEXCOORD0; };
        half Visible(float fog)
        {
        #if defined(FOG_LINEAR) || defined(FOG_EXP) || defined(FOG_EXP2)
            return ComputeFogIntensity(fog);
        #else
            return 1;
        #endif
        }
        Sortie vert(Entree i)
        {
            Sortie o;
            o.position = TransformObjectToHClip(i.position.xyz);
            o.color = i.color.rgb;
            o.fog = ComputeFogFactor(o.position.z);
            return o;
        }
        ENDHLSL
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off
            Offset -1, -1
            Blend DstColor One
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            half4 frag(Sortie i) : SV_Target { return half4(i.color * (_Force * Visible(i.fog)), 1); }
            ENDHLSL
        }
    }
}
