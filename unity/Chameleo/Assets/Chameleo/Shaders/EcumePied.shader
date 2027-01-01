// Écume au pied des cascades de la map 1 : un disque posé sur la rivière. Des anneaux d'écume irréguliers naissent sous la chute et s'élargissent
// en s'effaçant ; le cœur reste blanc et bouillonne. UV : position en mètres depuis le pied de la chute ; couleur de sommet inutile.
Shader "Chameleo/EcumePied"
{
    Properties
    {
        _Foam ("Écume", Color) = (0.93, 1, 1, 1)
        _Water ("Eau brassée", Color) = (0.3, 0.8, 0.84, 1)
        _Size ("Rayon (m, en travers ; vers l'avant)", Vector) = (4, 3, 0, 0)
        _Wide ("Demi-largeur de la chute (m)", Float) = 2
        _Speed ("Vitesse (m/s)", Float) = 0.55
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Ecume"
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
                half4 _Foam, _Water;
                float4 _Size;
                float _Wide, _Speed;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float fog : TEXCOORD1; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                o.fog = ComputeFogFactor(o.positionCS.z);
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

            half4 Frag(Varyings i) : SV_Target
            {
                // distance au trait où l'eau tombe (large comme la chute), étirée à la taille du disque : 0 au pied, 1 au bord
                float2 d = float2(max(abs(i.uv.x) - _Wide * 0.75, 0.0) / max(_Size.x - _Wide * 0.75, 0.1), i.uv.y / _Size.y);
                float r = length(d), t = _Time.y * _Speed;
                float2 p = i.uv * 1.3;
                float wobble = Noise(p + float2(0.0, -t)) * 0.6 + Noise(p * 2.7 + float2(t * 0.7, 3.0)) * 0.4;
                float ring = sin((r * 2.6 - t * 0.55 + wobble * 0.55) * 6.2832);
                float rings = smoothstep(0.35, 0.95, ring) * smoothstep(0.25, 0.6, wobble);
                float heart = smoothstep(0.55, 0.0, r + (wobble - 0.5) * 0.7);
                float fade = smoothstep(1.0, 0.35, r);
                half foam = saturate(heart + rings * fade * 0.75);
                half3 col = MixFog(lerp(_Water.rgb, _Foam.rgb, foam), i.fog);
                return half4(col, saturate(foam * 0.92 + fade * 0.28) * smoothstep(1.0, 0.8, r));
            }
            ENDHLSL
        }
    }
    Fallback Off
}
