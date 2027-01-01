Shader "Chameleo/Lumiere Posee"
{
    // Lumière d'un cristal ou d'une lanterne sur le sol de la grotte. Unity n'éclaire chaque objet qu'avec quatre lumières ; le sol, d'un
    // seul bloc, restait donc plat. Une copie du sol, seulement autour de chaque source, l'éclaircit et le teinte : la matière reste visible.
    Properties
    {
        _Force ("Force", Range(0, 4)) = 1
        _Souffle ("Respiration", Range(0, 0.4)) = 0.08
        [Enum(Multiplie, 2, Ajoute, 1)] _Melange ("Mélange avec le sol", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-40" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_Melange] One
            ZWrite Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Force, _Souffle, _Melange;
            CBUFFER_END

            struct Entree { float4 position : POSITION; half4 color : COLOR; float4 place : TEXCOORD0; };
            struct Sortie { float4 position : SV_POSITION; half3 color : COLOR; float4 place : TEXCOORD0; float fog : TEXCOORD1; };

            // sans brouillard dans la scène, ComputeFogIntensity rend 0 : tout s'éteindrait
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
                o.place = i.place;                                    // écart à la source, en rayons ; w : décalage de la respiration
                o.fog = ComputeFogFactor(o.position.z);
                return o;
            }

            half4 frag(Sortie i) : SV_Target
            {
                half k = saturate(1.0 - dot(i.place.xyz, i.place.xyz));
                k *= k * (1.0 + _Souffle * sin(_Time.y * 0.9 + i.place.w));
                return half4(i.color * (k * _Force * Visible(i.fog)), 1);
            }
            ENDHLSL
        }
    }
}
