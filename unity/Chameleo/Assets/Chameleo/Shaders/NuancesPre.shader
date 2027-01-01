Shader "Chameleo/Nuances Pre"
{
    // Prairies : un seul vert partout les rendait plates. Cette copie de l'herbe multiplie sa couleur par de larges taches douces, tantôt
    // plus chaudes et claires, tantôt plus fraîches et sombres. Ombres, lumière et matière de l'herbe restent les siennes.
    Properties
    {
        _Clair ("Herbe au soleil", Color) = (1.22, 1.1, 0.78, 1)
        _Frais ("Herbe fraîche", Color) = (0.72, 0.9, 0.86, 1)
        _Force ("Force", Range(0, 1)) = 0.8
        _Taille ("Taches par mètre", Float) = 0.11
    }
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
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Clair, _Frais;
                float _Force, _Taille;
            CBUFFER_END
            struct Entree { float4 position : POSITION; };
            struct Sortie { float4 position : SV_POSITION; float2 sol : TEXCOORD0; float fog : TEXCOORD1; };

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
                float3 w = TransformObjectToWorld(i.position.xyz);
                o.position = TransformWorldToHClip(w);
                o.sol = w.xz;
                o.fog = ComputeFogFactor(o.position.z);
                return o;
            }

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), u.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), u.x), u.y);
            }

            half4 frag(Sortie i) : SV_Target
            {
                float2 p = float2(i.sol.x * 0.8 - i.sol.y * 0.6, i.sol.x * 0.6 + i.sol.y * 0.8) * _Taille;      // de biais : la grille du bruit ne suit pas la carte
                half n = Noise(p) * 0.6 + Noise(p * 2.7 + 19.0) * 0.28 + Noise(p * 9.0 + 7.0) * 0.12;
                n = smoothstep(0.28, 0.72, n);
                half3 teinte = lerp(_Frais.rgb, _Clair.rgb, n);
                half k = _Force * Visible(i.fog);
                return half4(lerp(half3(1, 1, 1), teinte, k) * 0.5, 1);
            }
            ENDHLSL
        }
    }
}
