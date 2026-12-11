// Eau lumineuse des petits ruisseaux colorés de la map 1 (et de leurs cascades). Les UV viennent de Blender
// (blender/scripts/refonte/n1_ruisseaux.py) : u en travers du courant (0 → 1), v en mètres le long du courant.
// Des traînées claires descendent avec le courant, le milieu est plus vif que les berges, quelques éclats scintillent ;
// la couleur est émise (le ruisseau éclaire un peu la forêt à travers le bloom), et le brouillard de la scène s'applique.
Shader "Chameleo/Ruisseau"
{
    Properties
    {
        [HDR] _Color ("Couleur de l'eau", Color) = (0.25, 0.55, 1, 1)
        _DeepColor ("Couleur des berges (eau profonde)", Color) = (0.05, 0.12, 0.3, 1)
        _Glow ("Lumière émise", Float) = 1.1
        _Alpha ("Opacité", Range(0, 1)) = 0.82
        _Speed ("Vitesse du courant (m/s)", Float) = 0.7
        _Streaks ("Traînées (densité en travers)", Float) = 6
        _StreakLength ("Longueur des traînées (m)", Float) = 0.8
        _EdgeSoft ("Fondu des berges", Range(0.01, 0.5)) = 0.18
        _Sparkle ("Éclats", Range(0, 2)) = 0.6
        _Foam ("Écume (blanc dans les traînées)", Range(0, 1)) = 0.35
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Ruisseau"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color, _DeepColor;
                float _Glow, _Alpha, _Speed, _Streaks, _StreakLength, _EdgeSoft, _Sparkle, _Foam;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                float fog : TEXCOORD3;
            };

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

            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float u = i.uv.x;
                float flow = i.uv.y - _Time.y * _Speed;                               // descend avec le courant
                float len = max(_StreakLength, 0.05);

                // traînées : deux bruits étirés le long du courant
                float n1 = Noise(float2(u * _Streaks, flow / len));
                float n2 = Noise(float2(u * _Streaks * 2.1 + 3.7, flow / len * 2.3 + 1.9));
                float streak = smoothstep(0.55, 0.92, n1 * 0.62 + n2 * 0.38);

                float centre = 1.0 - abs(u - 0.5) * 2.0;
                float edge = smoothstep(0.0, _EdgeSoft, u) * smoothstep(1.0, 1.0 - _EdgeSoft, u);

                half3 col = lerp(_DeepColor.rgb, _Color.rgb, saturate(0.3 + 0.7 * centre));
                col += _Color.rgb * streak * 0.7 + streak * _Foam;

                // petits éclats qui scintillent et suivent le courant
                float2 cell = floor(float2(u * 9.0, flow * 3.0));
                float h = Hash(cell);
                float twinkle = step(0.94, h) * saturate(sin(_Time.y * 5.0 + h * 40.0));
                col += twinkle * _Sparkle;

                // reflet du ciel en incidence rasante
                float3 n = normalize(i.normalWS) * (front ? 1.0 : -1.0);
                float3 view = normalize(GetWorldSpaceViewDir(i.positionWS));
                float fresnel = pow(1.0 - saturate(abs(dot(n, view))), 3.0);
                col += fresnel * 0.25;

                col *= _Glow;
                col = MixFog(col, i.fog);
                half alpha = saturate(_Alpha * edge * (0.78 + 0.22 * streak) + twinkle * 0.2 * edge);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
