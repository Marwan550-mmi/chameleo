// Ciel de l'archipel : couchant d'or à gauche, nuit violette du côté de l'orage, soleil bas, nuages étirés, premières étoiles ; l'aurore à la fin.
Shader "Chameleo/Archipel/Ciel"
{
    Properties { _Clouds ("Nuages", Range(0, 1)) = 0.6 }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "ArchipelCommun.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Clouds;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };
            Varyings Vert(float4 p : POSITION) { Varyings o; o.positionCS = TransformObjectToHClip(p.xyz); o.dir = p.xyz; return o; }
            half3 Hue(float h) { return saturate(abs(frac(h + float3(0, 0.667, 0.333)) * 6 - 3) - 1); }
            half4 Frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                half west = saturate(0.5 - d.x * 0.75 - d.z * 0.15);
                half3 fog = unity_FogColor.rgb, zenith = _ArchipelZenith.rgb;
                half3 low = lerp(fog * half3(0.86, 0.74, 1.02), lerp(fog, _MainLightColor.rgb * 0.62, 0.45), west);
                half3 col = lerp(low, zenith, smoothstep(-0.02, 0.62, d.y));
                float2 p = d.xz / max(d.y + 0.16, 0.07);
                float n = ArcNoise(p * float2(0.8, 2.6) + float2(_Time.y * 0.02, 0)) * 0.62 + ArcNoise(p * float2(2.3, 6.2) + float2(_Time.y * 0.03, 3)) * 0.38;
                half veil = smoothstep(0.5, 0.78, n) * smoothstep(0.0, 0.2, d.y) * _Clouds;
                col = lerp(col, lerp(half3(0.92, 0.5, 0.56), half3(1.0, 0.82, 0.56), west), veil * 0.75);
                half s = saturate(dot(d, _ArchipelSoleil.xyz));
                col += _MainLightColor.rgb * (pow(s, 5) * 0.16 + pow(s, 60) * 0.35 + pow(s, 400) * 0.6 + smoothstep(0.9958, 0.9966, s) * 1.6);
                float2 cell = floor(p * 26);
                half star = step(0.985, ArcHash(cell)) * smoothstep(0.25, 0.05, length(frac(p * 26) - 0.5)) * smoothstep(0.35, 0.7, d.y) * (1 - west);
                col += star * (0.5 + 0.5 * sin(_Time.y * 2 + ArcHash(cell + 7) * 30)) * 0.8;
                // aurore : grands rideaux de couleur quand le ciel est rendu
                half curtain = smoothstep(0.35, 0.9, ArcNoise(float2(d.x * 5 + sin(d.z * 3 + _Time.y * 0.1), _Time.y * 0.05)));
                half band = smoothstep(0.05, 0.25, d.y) * smoothstep(0.85, 0.4, d.y);
                col += Hue(d.x * 0.35 + d.y * 0.6 + _Time.y * 0.02) * curtain * band * _ArchipelAurore * 0.45;
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
