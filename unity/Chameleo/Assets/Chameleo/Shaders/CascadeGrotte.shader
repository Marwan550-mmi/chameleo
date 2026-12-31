// Cascades de la map 3 (grottes de cristal). UV posées par Niveau03LumiereBuilder.Eau : u en travers (0 → 1), v en mètres depuis la lèvre.
// Deux couches de filets doux (texture de la map 2) descendent, s'étirent et accélèrent avec la chute ; l'eau mousse en passant la lèvre,
// ses bords sont irréguliers et fondus, son pied se perd dans la brume du gouffre. Une seule couche transparente.
Shader "Chameleo/CascadeGrotte"
{
    Properties
    {
        [NoScaleOffset] _Flux ("Filets", 2D) = "gray" {}
        _Deep ("Eau dans l'ombre", Color) = (0.07, 0.19, 0.34, 1)
        _Body ("Eau", Color) = (0.2, 0.5, 0.68, 1)
        _Foam ("Écume", Color) = (0.8, 0.95, 1, 1)
        _Alpha ("Opacité", Range(0, 1)) = 0.86
        _Speed ("Vitesse", Float) = 0.55
        _FootTop ("Hauteur où le pied commence à se perdre", Float) = -8
        _FootEnd ("Hauteur où il a disparu", Float) = -27
        _Repeat ("Filets en largeur (1 : chute de 7 m)", Float) = 1
        _Edge ("Finesse des bords fondus", Float) = 1
        _LipAt ("Distance de la source à la lèvre", Float) = 0
        _Splash ("Niveau de l'eau où elle tombe", Float) = -1000
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Cascade"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Deep, _Body, _Foam;
                float _Alpha, _Speed, _FootTop, _FootEnd, _Repeat, _Edge, _LipAt, _Splash;
            CBUFFER_END
            TEXTURE2D(_Flux); SAMPLER(sampler_Flux);

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 normalWS : TEXCOORD1; float3 positionWS : TEXCOORD2; float fog : TEXCOORD3; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float u = i.uv.x * _Repeat, w = max(i.uv.y, 0.0);
                float fall = sqrt(w + 1.0);                                          // l'eau accélère : les filets s'allongent en descendant
                float t = _Time.y * _Speed;
                half a = SAMPLE_TEXTURE2D(_Flux, sampler_Flux, float2(u * 0.62 + 0.11, 0.42 * fall - t)).r;
                half b = SAMPLE_TEXTURE2D(_Flux, sampler_Flux, float2(u * 1.37 + 0.43 + 0.03 * sin(w * 0.6), 0.71 * fall - t * 1.7)).r;
                half broad = saturate((a - 0.6) * 2.6), fine = saturate((b - 0.6) * 2.6);
                half strand = saturate(broad * 0.65 + fine * 0.5);

                float side = min(i.uv.x, 1.0 - i.uv.x) * _Edge;
                half edge = smoothstep(0.05, 0.17, side + (broad - 0.5) * 0.05) * smoothstep(0.0, 0.9, w);   // la source naît en fondu
                half round_ = smoothstep(0.0, 0.42, side);                           // plus sombre vers les bords : la nappe paraît bombée
                half lip = saturate(1.0 - abs(w - _LipAt) / 3.2) * smoothstep(0.15, 0.75, fine + broad * 0.5);
                half splash = saturate(1.0 - (i.positionWS.y - _Splash) / 2.6) * smoothstep(-0.1, 0.5, fine + broad * 0.6);   // bouillon du pied
                half foot = saturate((_FootTop - i.positionWS.y) / (_FootTop - _FootEnd));

                half3 col = lerp(_Deep.rgb, _Body.rgb, saturate(round_ * 0.55 + strand * 0.45));
                col = lerp(col, _Foam.rgb, saturate(strand * strand * 0.62 + lip * 0.55 + splash * 0.8));
                half up = saturate(normalize(i.normalWS).y * 0.5 + 0.5);
                col *= lerp(0.82, 1.12, up);
                col = MixFog(col, i.fog);
                half alpha = edge * saturate(_Alpha * lerp(0.72, 1.0, strand) + (lip + splash) * 0.15) * (1.0 - foot * foot);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
