// Eau lumineuse des petits ruisseaux colorés de la map 1 (et de leurs cascades). Les UV viennent de Blender
// (blender/scripts/refonte/n1_ruisseaux.py) : u en travers du courant (0 → 1), v en mètres le long du courant.
// Eau profonde et saturée sur les berges, plus vive au milieu ; des rides lumineuses de la couleur du ruisseau descendent avec
// le courant (bruit à plusieurs échelles, ondulé : jamais de pointillés réguliers), le soleil y accroche des reflets, quelques
// éclats scintillent ; un réseau de fines lignes lumineuses dérive au fond et une écume irrégulière borde les rives.
// La couleur est émise (lueur à travers le bloom) ; le brouillard de la scène s'applique.
// Vasques : UV dans le sens du ruisseau (u en travers, v vers l'aval). Écume (disques) : u de 0,5 au centre à 0 au bord.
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
        _Shore ("Écume des berges", Range(0, 1)) = 0.5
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color, _DeepColor;
                float _Glow, _Alpha, _Speed, _Streaks, _StreakLength, _EdgeSoft, _Sparkle, _Foam, _Shore;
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
                float wobble = sin(i.uv.y * 2.3 + _Time.y * 1.7) * 0.35;              // les rides ondulent d'une berge à l'autre

                // rides : trois échelles de bruit étirées le long du courant
                float2 p = float2(u * _Streaks + wobble, flow / len);
                float n = Noise(p) * 0.5 + Noise(p * 2.3 + 7.1) * 0.3 + Noise(p * 5.2 + 3.3) * 0.2;
                float ripple = smoothstep(0.56, 0.78, n);

                float centre = 1.0 - abs(u - 0.5) * 2.0;
                float edge = smoothstep(0.0, _EdgeSoft, u) * smoothstep(1.0, 1.0 - _EdgeSoft, u);

                // eau profonde sur les berges, couleur vive au milieu, rides lumineuses de la même couleur (sans blanchir)
                half3 col = lerp(_DeepColor.rgb, _Color.rgb, smoothstep(0.05, 0.95, centre) * 0.8);
                col += _Color.rgb * ripple * 0.75 + ripple * ripple * _Foam;

                // reflets ondulants du fond (réseau de fines lignes qui dérivent avec le courant) : c'est ce qui fait lire « eau »
                float2 q = float2(u * 2.6, flow * 0.9);
                float c1 = Noise(q + float2(0.0, _Time.y * 0.11));
                float c2 = Noise(q * 1.15 + float2(5.2, -_Time.y * 0.17));
                float caustic = (1.0 - smoothstep(0.0, 0.075, abs(c1 - c2))) * smoothstep(0.1, 0.45, centre);
                col += (_Color.rgb * 0.6 + 0.35) * caustic * 0.7;

                // fine écume le long des berges, irrégulière
                float sd = min(u, 1.0 - u);
                float shore = smoothstep(0.05, 0.11, sd) * smoothstep(0.24, 0.13, sd) * smoothstep(0.35, 0.75, Noise(float2(u * 23.0, flow * 2.7)));
                col = lerp(col, half3(0.95, 0.98, 1.0), shore * _Shore);

                // reflets du soleil sur une surface ridée
                Light sun = GetMainLight();
                float3 n0 = normalize(i.normalWS) * (front ? 1.0 : -1.0);
                float nx = Noise(p * 1.7 + 11.0) - 0.5, nz = Noise(p * 1.7 + 23.0) - 0.5;
                float3 nrm = normalize(n0 + float3(nx, 0.0, nz) * 0.9);
                float3 view = normalize(GetWorldSpaceViewDir(i.positionWS));
                float glint = pow(saturate(dot(reflect(-sun.direction, nrm), view)), 48.0);
                col += sun.color * glint * 1.4;

                // petits éclats qui scintillent et suivent le courant
                float2 cell = floor(float2(u * 9.0, flow * 3.0));
                float h = Hash(cell);
                float twinkle = step(0.95, h) * saturate(sin(_Time.y * 5.0 + h * 40.0));
                col += twinkle * _Sparkle * _Color.rgb;

                float fresnel = pow(1.0 - saturate(abs(dot(n0, view))), 4.0);
                col += fresnel * 0.15;

                col *= _Glow;
                col = MixFog(col, i.fog);
                half alpha = saturate(edge * lerp(_Alpha * 0.55, _Alpha, centre) + (ripple * 0.15 + caustic * 0.2 + shore * _Shore * 0.4 + glint * 0.4 + twinkle * 0.2) * edge);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
