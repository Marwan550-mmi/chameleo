// Recolore une texture de caméléon (CharacterTint.cs, hors rendu : Graphics.Blit). Seuls les pixels proches de la teinte de la
// peau changent ; yeux, vêtements et accessoires restent intacts. Même calcul que l'aperçu du tableau de bord (teinte.js).
Shader "Hidden/Chameleo/Teinte"
{
    Properties { _MainTex ("Texture", 2D) = "white" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _Peau, _Cible;      // couleurs sRGB (telles qu'affichées)
            float _Fond;               // 1 : portrait à fond uni, le fond suit aussi la couleur

            float3 ToHsv(float3 c)
            {
                float v = max(c.r, max(c.g, c.b)), d = v - min(c.r, min(c.g, c.b));
                if (d < 1e-5) return float3(0, 0, v);
                float h = v == c.r ? (c.g - c.b) / d : v == c.g ? (c.b - c.r) / d + 2.0 : (c.r - c.g) / d + 4.0;
                return float3(frac(h / 6.0 + 1.0), d / v, v);
            }

            float3 ToRgb(float3 c)
            {
                float3 k = fmod(float3(5, 3, 1) + c.x * 6.0, 6.0);
                return c.z - c.z * c.y * saturate(min(k, 4.0 - k));
            }

            float3 Read(float2 uv)
            {
                float3 c = tex2Dlod(_MainTex, float4(uv, 0, 0)).rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                c = LinearToGammaSpace(c);
                #endif
                return c;
            }

            float4 frag (v2f_img i) : SV_Target
            {
                float3 c = Read(i.uv), p = ToHsv(c), s = ToHsv(_Peau.rgb), t = ToHsv(_Cible.rgb);
                float gap = abs(frac(p.x - s.x + 0.5) - 0.5);
                float w = saturate((0.17 - gap) / 0.06) * saturate((p.y - 0.12) / 0.15);
                float3 skin = ToRgb(float3(frac(p.x + t.x - s.x + 1.0), saturate(p.y * t.y / s.y), saturate(p.z * clamp(t.z / s.z, 0.35, 1.6))));
                float3 o = lerp(c, skin, w);
                float b = _Fond * saturate((0.1 - distance(c, Read(float2(0.01, 0.99)))) / 0.05);
                o = lerp(o, _Cible.rgb * 0.52, b);
                #ifndef UNITY_COLORSPACE_GAMMA
                o = GammaToLinearSpace(o);
                #endif
                return float4(o, 1);
            }
            ENDCG
        }
    }
}
