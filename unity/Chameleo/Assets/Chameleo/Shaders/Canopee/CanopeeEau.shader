// Eau de la map 4 (ruisseaux, bassins, chutes). UV en mètres le long du courant ; sommet : r = écume de rive, g = pente (chute).
// Fond visible, lignes de courant stylisées, liseré d'écume, reflets du soleil. _Rainbow : l'arc-en-ciel remonte dans l'eau à la fin.
Shader "Chameleo/Canopee/Eau"
{
    Properties
    {
        _Shallow ("Eau claire", Color) = (0.24, 0.78, 0.76, 1)
        _Deep ("Eau profonde", Color) = (0.03, 0.3, 0.42, 1)
        _FoamColor ("Écume", Color) = (0.93, 1, 0.98, 1)
        _Speed ("Courant (m/s)", Float) = 0.9
        _FallSpeed ("Chute (m/s)", Float) = 5
        _Alpha ("Opacité", Range(0, 1)) = 0.8
        _Lines ("Lignes de courant", Range(0, 1)) = 0.45
        _Reveal ("Avancée de l'eau (0 à 1)", Range(0, 1)) = 1
        _Rainbow ("Arc-en-ciel", Range(0, 1)) = 0
        _Venom ("Venin", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "CanopeeCommun.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Shallow, _Deep, _FoamColor;
                float _Speed, _FallSpeed, _Alpha, _Lines, _Reveal, _Rainbow, _Venom;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; half4 color : TEXCOORD2; float3 uvFog : TEXCOORD3; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionWS.y += sin(_Time.y * 1.7 + o.positionWS.x * 1.3 + o.positionWS.z * 1.1) * 0.025 * (1 - v.color.g);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color;
                o.uvFog = float3(v.uv, ComputeFogFactor(o.positionCS.z));
                return o;
            }

            half3 Hue(float h) { return saturate(abs(frac(h + float3(0, 0.667, 0.333)) * 6 - 3) - 1); }

            half4 Frag(Varyings i) : SV_Target
            {
                float slope = saturate(i.color.g);
                float2 uv = i.uvFog.xy;
                float t = _Time.y;
                float v = uv.y - t * lerp(_Speed, _FallSpeed, slope);
                float2 stretch = lerp(float2(1.5, 0.42), float2(2.6, 0.16), slope);
                float wob = CanopeeNoise(uv * 0.7 + t * 0.12) * lerp(1.1, 0.35, slope);
                float a = CanopeeNoise(float2(uv.x * stretch.x + wob, v * stretch.y));
                float b = CanopeeNoise(float2(uv.x * stretch.x * 2.3 - wob, v * stretch.y * 1.9 + 7.3));
                // lignes de courant : crêtes fines du bruit, plus denses dans les chutes
                float ridge = 1 - abs(a * 2 - 1);
                float lines = smoothstep(lerp(0.955, 0.86, slope), lerp(0.965, 0.88, slope), ridge) * smoothstep(0.42, 0.46, b);
                float sheet = smoothstep(0.60, 0.63, a * 0.55 + b * 0.55) * slope;
                float shore = smoothstep(0.80, 0.84, i.color.r + (b - 0.5) * 0.5);
                float foam = saturate(lines * _Lines + sheet * 0.55 + shore * 0.75 + slope * 0.12);

                float3 vdir = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float3 n = normalize(i.normalWS);
                n = dot(n, vdir) < 0 ? -n : n;
                n = normalize(n + float3(a - 0.5, 0, b - 0.5) * 0.55);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half shade = 0.45 + 0.55 * sun.shadowAttenuation;
                half fres = pow(1 - saturate(dot(n, vdir)), 4);
                half3 col = lerp(_Deep.rgb, _Shallow.rgb, saturate(0.25 + 0.6 * a + 0.35 * slope));
                col = lerp(col, Hue(uv.x * 0.09 + i.positionWS.z * 0.03 - t * 0.12 + a * 0.15) * 0.9 + 0.1, _Rainbow * 0.72);
                col = lerp(col, half3(0.42, 0.72, 0.08) * (0.4 + 0.8 * a), _Venom * 0.85);
                half3 amb = SampleSH(half3(0, 1, 0));
                // l'eau garde sa couleur : la lumière du lieu l'éclaire plus qu'elle ne la teinte
                half3 warm = lerp(sun.color, dot(sun.color, half3(0.3, 0.59, 0.11)).xxx, 0.65);
                amb = lerp(amb, dot(amb, half3(0.3, 0.59, 0.11)).xxx, 0.5);
                col = col * (warm * shade * 0.75 + amb * 0.75) + col * (_Rainbow * 0.5 + _Venom * 0.25);
                col = lerp(col, _FoamColor.rgb * (warm * shade * 0.7 + amb * 0.6 + _Rainbow * 0.2), foam);
                col += fres * unity_FogColor.rgb * 0.45;
                half spark = pow(saturate(dot(n, normalize(sun.direction + vdir))), 140) * sun.shadowAttenuation;
                col += sun.color * spark * 1.4;
                float cut = _Reveal >= 0.999 ? 1 : smoothstep(0, 0.6, _Reveal * 26 - uv.y + (a - 0.5));
                half alpha = saturate(_Alpha + foam * 0.35 + fres * 0.15) * cut * i.color.a;
                return half4(MixFog(col, i.uvFog.z), alpha);
            }
            ENDHLSL
        }
    }
}
