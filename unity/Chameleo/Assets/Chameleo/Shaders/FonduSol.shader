Shader "Chameleo/Fondu Sol"
{
    // Passage d'une salle à l'autre : le sol changeait de teinte par bandes. Cette copie multiplie chaque bande par un dégradé (couleur des
    // sommets, 0,5 = inchangé) qui la raccorde à ses voisines ; lumière et matière du sol restent les siennes.
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-45" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend DstColor SrcColor
            ZWrite Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Entree { float4 position : POSITION; half4 color : COLOR; };
            struct Sortie { float4 position : SV_POSITION; half3 color : COLOR; };
            Sortie vert(Entree i)
            {
                Sortie o;
                o.position = TransformObjectToHClip(i.position.xyz);
                o.color = i.color.rgb;
                return o;
            }
            half4 frag(Sortie i) : SV_Target { return half4(i.color, 1); }
            ENDHLSL
        }
    }
}
